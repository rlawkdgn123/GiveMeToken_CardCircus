using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BalanceTuner.Data;
using BalanceTuner.Input;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Events;

namespace BalanceTuner.Eval.Default
{
    /// <summary>
    /// [잠정 · 교체 대상] 이 평가 로직은 옛 풀(4절 45행)으로 파이프라인을 시험하려고 쓴 것이라 굳히지 않는다. T105 새 카드 모델·새 풀·N40 실제 전투가 나오면
    /// 새 구현이 <see cref="ICandidateEvaluator"/> 자리에 들어가고 이 폴더(Eval/Default)는 통째로 대체된다. 아래는 시험 당시의 동작 설명이다.
    /// 후보(적 덱 행 45개)를 ENEMY_DECK_1 7-1절 그대로 평가한다: 칸마다 코어 전투(CombatBenchmark.Measure)를 돌리고,
    /// 탈락 조건을 검사하고, 점수를 매긴다. 같은 입력이면 항상 같은 결과다(시드 고정, 칸마다 독립 실행).
    /// </summary>
    public sealed class Evaluator
    {
        private const double Epsilon = 1e-9;


        private readonly ToolDataSet data;
        private readonly EvaluationSettings settings;
        private readonly ILookup<(int Visits, CombatBuildArchetype Archetype), CombatBuildSnapshot> builds;
        private readonly Func<string, CardDefinition> cardLookup;

        public Evaluator(ToolDataSet data, EvaluationSettings settings = null)
        {
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            this.settings = settings ?? new EvaluationSettings();
            // 상점 경로는 적과 무관하므로 한 번만 만든다(BossEventBenchmarkMenu와 같은 코호트).
            builds = new CombatBuildGenerator(data.Shop.Settings, data.Combat)
                .GenerateCohort(this.settings.ShopSeed, this.settings.CohortCount, data.Shop.StartingDice("basic"))
                .ToLookup(snapshot => (snapshot.Visits, snapshot.Archetype));
            cardLookup = data.CardLookup;
        }

        public EvaluationSettings Settings => settings;

        /// <summary>팩 p의 진입 순서 o 행을 따로 EnemyDefinition으로 만든다(CombatData의 같은 자리 행을 입력 파일 행으로 대체).</summary>
        public EnemyDefinition BuildEnemy(DraftRow row)
        {
            var combat = data.Combat;
            var template = row.Tier == EnemyTier.Boss
                ? combat.Enemies.GetBoss(row.Pack, row.Order)
                : combat.Enemies.Get(row.Pack, row.Order, row.Tier);
            string id = row.Tier == EnemyTier.Boss
                ? $"boss-{row.Pack}-order-{row.Order}"
                : $"pack-{row.Pack}-order-{row.Order}-{row.Tier.ToString().ToLowerInvariant()}";
            var spec = ToolDataLoader.ToDeck(id, row.Deck);
            if (spec == null)
                throw new ArgumentException($"{row.Label}: the enemy deck row is empty.");
            return new EnemyDefinition(id, row.Order, row.Tier, row.Manpower, template.CardsPerAction,
                template.AttackDiceCount, template.AttackFaces, template.ArtKey, template.BossPhase, template.BossOf,
                template.NameId, spec, row.Pack);
        }

        public EvaluationResult Evaluate(DeckDraft candidate, DeckDraft baseline = null)
        {
            var clock = Stopwatch.StartNew();
            var combat = data.Combat;
            var enemies = candidate.Rows.ToDictionary(row => row.Key, BuildEnemy);
            var warnings = new List<string>();
            if (candidate.IsPartial)
                warnings.Add($"발췌 입력: 적 덱 행 {candidate.Rows.Count}/{DeckDraft.FullRowCount}행. 파이프라인 시험용이며 단조성은 양쪽 행이 있는 쌍만 비교하고 일반 쉬움·이벤트·보스 항은 있는 행만 센다.");
            if (candidate.ThemePools == null || candidate.ThemePools.Count < DeckDraft.PackCount)
                warnings.Add("입력 파일에 themePools(팩 1~3 테마 카드 풀)가 없어 테마 검사를 건너뛰었다.");
            foreach (var row in candidate.Rows)
            {
                var template = row.Tier == EnemyTier.Boss
                    ? combat.Enemies.GetBoss(row.Pack, row.Order)
                    : combat.Enemies.Get(row.Pack, row.Order, row.Tier);
                if (template.Manpower != row.Manpower)
                    warnings.Add($"{row.Label}: 입력 인력 {row.Manpower} ≠ 데이터 JSON 같은 자리 행 {template.Manpower}.");
                if (row.Tier == EnemyTier.Boss && template.BossPhase == null &&
                    (row.Deck.phasePlayBonus != 0 || !string.IsNullOrEmpty(row.Deck.phaseRefill)))
                    warnings.Add($"{row.Label}: 전환 필드가 있지만 데이터 JSON 보스 행에 bossPhase가 없어 전환이 일어나지 않는다.");
                if (!string.IsNullOrEmpty(row.UnsupportedStatAdjustment))
                    warnings.Add($"{row.Label}: 카드 스탯 조정 「{row.UnsupportedStatAdjustment}」은 코어에 아직 없어 미지원(무시, 기본 카드 스탯으로 평가).");
            }

            // 1) 칸 계획: 보스 36, 일반 쉬움 6, 이벤트 27, 행별 다양성 칸(같은 조건이면 칸을 공유).
            var keys = new HashSet<CellKey>();
            foreach (var row in candidate.Rows)
            {
                if (row.Tier == EnemyTier.Boss)
                {
                    foreach (var archetype in new[] { CombatBuildArchetype.Equal, CombatBuildArchetype.Focused })
                    foreach (int leverage in settings.BossLeverageTenths)
                        keys.Add(BossKey(row, archetype, leverage));
                }
                else if (row.Tier == EnemyTier.Easy && row.Order == 1)
                {
                    foreach (int leverage in settings.EasyLeverageTenths)
                        keys.Add(EasyKey(row, leverage));
                }
                else if (row.Tier == EnemyTier.Medium)
                {
                    foreach (var archetype in (CombatBuildArchetype[])Enum.GetValues(typeof(CombatBuildArchetype)))
                        keys.Add(EventKey(row, archetype));
                }

                keys.Add(DiversityKey(row));
            }

            // 2) 칸 실행(칸마다 독립이라 병렬로 돌려도 결과가 같다).
            var cells = new ConcurrentDictionary<CellKey, CellResult>();
            Parallel.ForEach(keys.OrderBy(key => key.Pack).ThenBy(key => key.Order).ThenBy(key => key.Tier)
                    .ThenBy(key => key.Archetype).ThenBy(key => key.LeverageTenths),
                new ParallelOptions { MaxDegreeOfParallelism = settings.MaxParallelism },
                key => cells[key] = RunCell(key, enemies[(key.Pack, key.Order, key.Tier)]));
            int battles = cells.Values.Sum(cell => cell.Result.Trials);

            // 3) 행별 압력·다양성.
            var rows = new List<RowEvaluation>();
            foreach (var row in candidate.Rows)
            {
                var enemy = enemies[row.Key];
                var pressure = PressureCalculator.Compute(enemy.Deck, cardLookup);
                var diversityKey = DiversityKey(row);
                rows.Add(new RowEvaluation(row, enemy, pressure, diversityKey, cells[diversityKey].Result, cells[diversityKey].MeanDistinctTurnSizes));
            }

            var eliminations = new List<string>();
            var scoreItems = new List<ScoreItem>();
            EvaluateBoss(candidate, cells, eliminations, scoreItems);
            EvaluateEasy(candidate, cells, eliminations, scoreItems);
            EvaluateEvents(candidate, cells, eliminations, scoreItems);
            var themeViolations = CheckThemes(candidate);
            eliminations.AddRange(themeViolations.Select(text => "테마: " + text));
            var monotonicity = CheckMonotonicity(rows);
            eliminations.AddRange(monotonicity.Select(text => "단조성: " + text));
            EvaluateDiversity(rows, scoreItems);
            // T115 적 방어도 한도(B ≤ 비율 × E): 옛 카드 모델은 B를 못 재서 지금은 정의만 있고 미측정이다(탈락 판정에 쓰지 않는다).
            int defenseUnmeasured = 0;
            foreach (var row in rows)
            {
                switch (EnemyDefenseCondition.Check(row.EnemyDefensePerTurn, row.Pressure.TurnHit, settings.EnemyDefenseCapRatio))
                {
                    case EnemyDefenseStatus.Unmeasured:
                        defenseUnmeasured++;
                        break;
                    case EnemyDefenseStatus.Violation:
                        eliminations.Add(Invariant($"방어도(T115): {row.Row.Label} 턴당 적 방어도 {row.EnemyDefensePerTurn:F2} > {settings.EnemyDefenseCapRatio:0.##} × E {row.Pressure.TurnHit:F2}"));
                        break;
                }
            }

            warnings.Add($"{EnemyDefenseCondition.Name}: {EnemyDefenseCondition.Definition(settings.EnemyDefenseCapRatio)} — 이 잠정 평가기는 B(턴당 적 방어도)를 아직 재지 않으므로 정의만 있고 {defenseUnmeasured}/{rows.Count}행 {EnemyDefenseMetric.Unmeasured}(탈락 판정에 쓰지 않음).");

            int changed = baseline == null ? 0 : ChangeCounter.Count(baseline, candidate);
            scoreItems.Add(new ScoreItem("변경량(초안 대비 바뀐 상수 개수)", Scoring.changeWeight, 1, changed, 1, changed == 0 ? 0 : 1,
                "적을수록 좋음 (개당 " + Scoring.changeWeight.ToString("0.##", CultureInfo.InvariantCulture) + ")"));
            if (Scoring.IsEmpty)
                warnings.Add("점수 설정(입력 설정 파일 scoring)이 없어 점수 항 가중치가 모두 0이다.");

            clock.Stop();
            return new EvaluationResult
            {
                Candidate = candidate,
                Settings = settings,
                Cells = cells,
                Rows = rows,
                Eliminations = eliminations,
                MonotonicityViolations = monotonicity,
                ThemeViolations = themeViolations,
                Warnings = warnings,
                ScoreItems = scoreItems,
                ChangedConstants = changed,
                BattleCount = battles,
                Elapsed = clock.Elapsed
            };
        }

        // ───────────── 칸 조건 ─────────────

        public CellKey BossKey(DraftRow row, CombatBuildArchetype archetype, int leverageTenths) =>
            new CellKey(row.Pack, row.Order, EnemyTier.Boss, archetype, leverageTenths, row.Order * data.Shop.Settings.Shop.PhaseSize,
                settings.BossStartingHealth[row.Order - 1]);

        public CellKey EasyKey(DraftRow row, int leverageTenths) =>
            new CellKey(row.Pack, row.Order, EnemyTier.Easy, CombatBuildArchetype.BasicOnly, leverageTenths, 0, data.Combat.Rules.StartingHealth);

        public CellKey EventKey(DraftRow row, CombatBuildArchetype archetype) =>
            new CellKey(row.Pack, row.Order, EnemyTier.Medium, archetype, data.Events.LeverageTenths,
                (row.Order - 1) * data.Shop.Settings.Shop.PhaseSize, data.Combat.Rules.StartingHealth);

        /// <summary>
        /// 행별 T95 지표를 재는 칸. 보스는 보스 36칸 중 균등·L 2.0 칸과 같은 조건, 나머지는 균등 빌드·진입 순서 시작 시점·이벤트 레버리지(L 1.0).
        /// </summary>
        public CellKey DiversityKey(DraftRow row) => row.Tier == EnemyTier.Boss
            ? BossKey(row, CombatBuildArchetype.Equal, 20)
            : new CellKey(row.Pack, row.Order, row.Tier, CombatBuildArchetype.Equal, data.Events.LeverageTenths,
                (row.Order - 1) * data.Shop.Settings.Shop.PhaseSize, data.Combat.Rules.StartingHealth);

        private CellResult RunCell(CellKey key, EnemyDefinition enemy)
        {
            var snapshots = builds[(key.Visits, key.Archetype)].ToArray();
            if (snapshots.Length != settings.CohortCount)
                throw new InvalidOperationException($"Expected {settings.CohortCount} snapshots for {key.Archetype}/{key.Visits}, got {snapshots.Length}.");

            var chapter = data.Events.GetChapter(key.Order);
            var options = EventGoals.All.Select(goal => new EventOption(EventOptionKind.Battle, new[] { goal }, EventRewardKind.Card)).ToArray();
            var met = new int[options.Length];
            var result = new CombatBenchmark().Measure(data.Combat, enemy, key.LeverageTenths, snapshots, settings.Trials,
                settings.BattleSeed, startingHealth: key.StartingHealth, enemyCards: data.CardLookup,
                victoryObjective: battle =>
                {
                    for (int index = 0; index < options.Length; index++)
                    {
                        if (EventRules.MeetsGoals(options[index], chapter, battle.CardsSubmitted, battle.IncomingDamage, battle.DidOverkill))
                            met[index]++;
                    }

                    return true;
                });
            return new CellResult(key, result, met, result.MeanDistinctTurnSizes);
        }

        // ───────────── 탈락 조건·점수 ─────────────

        // 점수는 T117 식: 항 점수 = 그 항 칸·행들의 (구간 밖 거리 ÷ 척도)의 평균. 가중치·척도·목표 구간은 모두 입력 설정 파일
        // (scoring)이 정하고 코드에는 없다. 탈락선(허용 범위)은 잠정 평가기 안에 있다(교체 대상).
        private ScoringSettings Scoring => settings.Scoring ?? ScoringSettings.None;

        private ScoreItem Item(string name, string termKey, double sumDistance, int count, int outside, string tier = null)
        {
            var term = Scoring.Term(termKey);
            return new ScoreItem(name, term.weight, term.scale, sumDistance, count, outside, term.IntervalFull());
        }

        private void EvaluateBoss(DeckDraft candidate, IReadOnlyDictionary<CellKey, CellResult> cells,
            List<string> eliminations, List<ScoreItem> items)
        {
            var termL2 = Scoring.Term("bossL2");
            var termL5 = Scoring.Term("bossL5");
            double distance2 = 0, distance5 = 0;
            int count2 = 0, count5 = 0, outside2 = 0, outside5 = 0;
            foreach (var row in candidate.Rows.Where(row => row.Tier == EnemyTier.Boss))
            foreach (var archetype in new[] { CombatBuildArchetype.Equal, CombatBuildArchetype.Focused })
            foreach (int leverage in settings.BossLeverageTenths)
            {
                var cell = cells[BossKey(row, archetype, leverage)];
                double rate = cell.WinRate * 100;
                string name = $"{row.Label} {ArchetypeName(archetype)} L{leverage / 10m:F1}";
                if (leverage == 20)
                {
                    double miss = termL2.Distance(rate);
                    distance2 += miss;
                    count2++;
                    if (miss > 0) outside2++;
                    if (rate < 55 || rate > 85)
                        eliminations.Add(Invariant($"보스 {name} 승률 {rate:F1}% (허용 55~85%)"));
                }
                else
                {
                    double miss = termL5.Distance(rate);
                    distance5 += miss;
                    count5++;
                    if (miss > 0) outside5++;
                    if (rate > 35)
                        eliminations.Add(Invariant($"보스 {name} 승률 {rate:F1}% (허용 35% 이하)"));
                }
            }

            items.Add(Item("보스 L=2.0 승률", "bossL2", distance2, count2, outside2));
            items.Add(Item("보스 L=3.0 승률", "bossL5", distance5, count5, outside5));
        }

        private void EvaluateEasy(DeckDraft candidate, IReadOnlyDictionary<CellKey, CellResult> cells,
            List<string> eliminations, List<ScoreItem> items)
        {
            var term1 = Scoring.Term("easyL1");
            var term5 = Scoring.Term("easyL5");
            double distance1 = 0, distance5 = 0;
            int count1 = 0, count5 = 0, outside1 = 0, outside5 = 0;
            foreach (var row in candidate.Rows.Where(row => row.Tier == EnemyTier.Easy && row.Order == 1))
            foreach (int leverage in settings.EasyLeverageTenths)
            {
                var cell = cells[EasyKey(row, leverage)];
                double rate = cell.WinRate * 100;
                string name = $"{row.Label} 기본 덱·상점 0 L{leverage / 10m:F1}";
                if (leverage == 10)
                {
                    double miss = term1.Distance(rate);
                    distance1 += miss;
                    count1++;
                    if (miss > 0) outside1++;
                    if (rate < 90)
                        eliminations.Add(Invariant($"일반 {name} 승률 {rate:F1}% (허용 90% 이상)"));
                }
                else
                {
                    double miss = term5.Distance(rate);
                    distance5 += miss;
                    count5++;
                    if (miss > 0) outside5++;
                    if (rate > 80)
                        eliminations.Add(Invariant($"일반 {name} 승률 {rate:F1}% (허용 80% 이하, 무위험)"));
                }
            }

            items.Add(Item("일반 1번째 쉬움 L=1.0 승률", "easyL1", distance1, count1, outside1));
            items.Add(Item("일반 1번째 쉬움 L=3.0 승률", "easyL5", distance5, count5, outside5));
        }

        public static string EventTermKey(string group) => group switch
        {
            "느슨" => "eventLoose",
            "빡빡" => "eventTight",
            _ => "eventOverkill"
        };

        private void EvaluateEvents(DeckDraft candidate, IReadOnlyDictionary<CellKey, CellResult> cells,
            List<string> eliminations, List<ScoreItem> items)
        {
            var distance = new Dictionary<string, double> { ["느슨"] = 0, ["빡빡"] = 0, ["오버킬"] = 0 };
            var count = new Dictionary<string, int> { ["느슨"] = 0, ["빡빡"] = 0, ["오버킬"] = 0 };
            var outside = new Dictionary<string, int> { ["느슨"] = 0, ["빡빡"] = 0, ["오버킬"] = 0 };
            foreach (var row in candidate.Rows.Where(row => row.Tier == EnemyTier.Medium))
            foreach (var archetype in (CombatBuildArchetype[])Enum.GetValues(typeof(CombatBuildArchetype)))
            {
                var cell = cells[EventKey(row, archetype)];
                for (int index = 0; index < EventGoals.All.Length; index++)
                {
                    string goal = EventGoals.All[index];
                    string group = EventGoals.Group(goal);
                    double rate = cell.GoalRate(index) * 100;
                    (double killLow, double killHigh) = group switch
                    {
                        "느슨" => (55.0, 95.0),
                        "빡빡" => (5.0, 45.0),
                        _ => (60.0, 95.0)
                    };
                    double miss = Scoring.Term(EventTermKey(group)).Distance(rate);
                    distance[group] += miss;
                    count[group]++;
                    if (miss > 0) outside[group]++;
                    if (rate < killLow || rate > killHigh)
                        eliminations.Add(Invariant($"이벤트 {row.Label} {ArchetypeName(archetype)} {GoalName(goal)} 달성률 {rate:F1}% (허용 {killLow:F0}~{killHigh:F0}%)"));
                }
            }

            items.Add(Item("이벤트 느슨(장수·피해)", "eventLoose", distance["느슨"], count["느슨"], outside["느슨"]));
            items.Add(Item("이벤트 빡빡(장수·피해)", "eventTight", distance["빡빡"], count["빡빡"], outside["빡빡"]));
            items.Add(Item("이벤트 오버킬", "eventOverkill", distance["오버킬"], count["오버킬"], outside["오버킬"]));
        }

        private void EvaluateDiversity(IReadOnlyList<RowEvaluation> rows, List<ScoreItem> items)
        {
            var termKinds = Scoring.Term("playKinds");
            var termCards = Scoring.Term("distinctCards");
            var termCv = Scoring.Term("turnHitCv");
            var termMax = Scoring.Term("maxOverMean");
            double kindsMiss = 0, cardsMiss = 0, cvMiss = 0, maxMiss = 0;
            int kindsOut = 0, cardsOut = 0, cvOut = 0, maxOut = 0;
            foreach (var row in rows)
            {
                string tier = row.Row.Tier.ToString();
                double kinds = termKinds.Distance(row.PlayKinds, tier);
                double cards = termCards.Distance(row.Diversity.MeanDistinctEnemyCards, tier);
                double cv = termCv.Distance(row.Diversity.TurnHitCv, tier);
                double max = termMax.Distance(row.Diversity.MaxOverMeanTurnHit, tier);
                kindsMiss += kinds; cardsMiss += cards; cvMiss += cv; maxMiss += max;
                if (kinds > 0) kindsOut++;
                if (cards > 0) cardsOut++;
                if (cv > 0) cvOut++;
                if (max > 0) maxOut++;
            }

            items.Add(Item("다양성: 턴당 장수 종류", "playKinds", kindsMiss, rows.Count, kindsOut, "Medium"));
            items.Add(Item("다양성: 전투당 실제 카드 종류", "distinctCards", cardsMiss, rows.Count, cardsOut, "Medium"));
            items.Add(Item("다양성: 턴 타격 합 CV", "turnHitCv", cvMiss, rows.Count, cvOut));
            items.Add(Item("다양성: 최대 S ÷ 평균 S", "maxOverMean", maxMiss, rows.Count, maxOut));
            items.Add(new ScoreItem(EnemyDefenseMetric.Name + " — " + EnemyDefenseMetric.Unmeasured, EnemyDefenseMetric.Weight, 1, 0, rows.Count, 0,
                EnemyDefenseMetric.WeightNote, unmeasured: true));

            // T117 새 항: 적 방어도에 막힌 플레이어 피해 비율(전투당). 옛 카드 모델에는 방어도가 없어 측정 불가 → 정의만, 미측정(점수 0).
            var blocked = Scoring.Term("blockedDamageRatio");
            items.Add(new ScoreItem("적 방어도에 막힌 플레이어 피해 비율(전투당) — " + EnemyDefenseMetric.Unmeasured, blocked.weight, blocked.scale, 0, 0, 0,
                blocked.Interval() + " %", unmeasured: true));
        }

        private static IReadOnlyList<string> CheckThemes(DeckDraft candidate)
        {
            var violations = new List<string>();
            if (candidate.ThemePools == null || candidate.ThemePools.Count < DeckDraft.PackCount)
                return violations; // 입력 파일이 테마 풀을 주지 않으면 검사하지 않는다(경고는 Evaluate가 낸다)
            foreach (var row in candidate.Rows)
            {
                var pool = candidate.ThemePools[row.Pack - 1];
                var outside = row.Deck.cards.Where(id => !pool.Contains(id)).Distinct().ToArray();
                if (outside.Length != 0)
                    violations.Add($"{row.Label} 덱에 팩 {row.Pack} 테마 풀 밖의 카드 {string.Join(", ", outside)}");
                var excluded = row.Deck.cards.Where(id => candidate.ExcludedCards.Contains(id)).Distinct().ToArray();
                if (excluded.Length != 0)
                    violations.Add($"{row.Label} 덱에 적 덱 제외 카드 {string.Join(", ", excluded)}");
            }

            return violations;
        }

        /// <summary>2-1절 진행 단조성 세 조건. 압력 P는 행 상수로 정확 계산한 값이고 테마가 달라도 진입 순서·등급으로 비교한다.</summary>
        private static IReadOnlyList<string> CheckMonotonicity(IReadOnlyList<RowEvaluation> rows)
        {
            var violations = new List<string>();
            var tiers = (EnemyTier[])Enum.GetValues(typeof(EnemyTier));
            // 발췌 입력(IsPartial)에서는 그 자리 행이 없을 수 있다 → null이고, 비교는 양쪽 행이 있는 쌍만 한다.
            RowEvaluation Max(int order, EnemyTier tier) => rows.Where(row => row.Row.Order == order && row.Row.Tier == tier).OrderByDescending(row => row.Pressure.Pressure).FirstOrDefault();
            RowEvaluation Min(int order, EnemyTier tier) => rows.Where(row => row.Row.Order == order && row.Row.Tier == tier).OrderBy(row => row.Pressure.Pressure).FirstOrDefault();
            string Describe(RowEvaluation row) => Invariant($"{row.Row.Label} P={row.Pressure.Pressure:F3}");

            // 조건 1: 한 챕터 안 쉬움 < 중간 < 어려움 < 엘리트 < 보스(모든 테마 조합).
            for (int order = 1; order <= DeckDraft.OrderCount; order++)
            for (int index = 0; index + 1 < tiers.Length; index++)
            {
                var low = Max(order, tiers[index]);
                var high = Min(order, tiers[index + 1]);
                if (low == null || high == null)
                    continue;
                if (!(low.Pressure.Pressure < high.Pressure.Pressure - Epsilon))
                    violations.Add($"[조건 1 챕터 안 {DraftRow.TierName(tiers[index])} < {DraftRow.TierName(tiers[index + 1])}] {Describe(low)} ≥ {Describe(high)}");
            }

            // 조건 2: 같은 등급은 진입 순서가 뒤일수록 크다.
            for (int order = 1; order < DeckDraft.OrderCount; order++)
            foreach (var tier in tiers)
            {
                var early = Max(order, tier);
                var late = Min(order + 1, tier);
                if (early == null || late == null)
                    continue;
                if (!(early.Pressure.Pressure < late.Pressure.Pressure - Epsilon))
                    violations.Add($"[조건 2 같은 등급 {order}번째 < {order + 1}번째 {DraftRow.TierName(tier)}] {Describe(early)} ≥ {Describe(late)}");
            }

            // 조건 3: 다음 챕터의 쉬움 ≥ 이전 챕터의 어려움.
            for (int order = 1; order < DeckDraft.OrderCount; order++)
            {
                var hard = Max(order, EnemyTier.Hard);
                var easy = Min(order + 1, EnemyTier.Easy);
                if (hard == null || easy == null)
                    continue;
                if (easy.Pressure.Pressure < hard.Pressure.Pressure - Epsilon)
                    violations.Add($"[조건 3 {order + 1}번째 쉬움 ≥ {order}번째 어려움] {Describe(easy)} < {Describe(hard)}");
            }

            return violations;
        }

        // ───────────── 도구 ─────────────

        private static double Outside(double value, double low, double high) =>
            value < low ? low - value : value > high ? value - high : 0;

        private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

        public static string ArchetypeName(CombatBuildArchetype archetype) => archetype switch
        {
            CombatBuildArchetype.BasicOnly => "기본",
            CombatBuildArchetype.Equal => "균등",
            CombatBuildArchetype.Focused => "집중",
            _ => archetype.ToString()
        };

        public static string GoalName(string goal) => goal switch
        {
            EventGoalKind.CardsLoose => "장수 느슨",
            EventGoalKind.CardsTight => "장수 빡빡",
            EventGoalKind.DamageLoose => "피해 느슨",
            EventGoalKind.DamageTight => "피해 빡빡",
            EventGoalKind.Overkill => "오버킬",
            _ => goal
        };
    }
}
