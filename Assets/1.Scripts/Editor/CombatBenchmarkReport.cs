using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.App.Simulation;
using Game.Core.Combat;

namespace Game.Editor
{
    internal static class CombatBenchmarkReport
    {
        internal static string Format(IReadOnlyList<CombatBenchmarkRow> rows, IEnumerable<CombatBuildSnapshot> snapshots,
            int cohortCount, int trialsPerMember, int cohortSeed, int battleSeed, CombatData combat, int maxCardsPerTrial)
        {
            var builds = snapshots.ToLookup(snapshot => (snapshot.Visits, snapshot.Archetype));
            var report = new StringBuilder();
            report.AppendLine("# 실제 전투 엔진 밸런스 검증");
            report.AppendLine();
            report.AppendLine(FormattableString.Invariant(
                $"적 {rows.Select(row => row.Enemy.Id).Distinct().Count()}행 × 레버리지 5단계 × 빌드 3종 × 상점 체크포인트 4개. **{rows.Count:N0}개 조합, 전투 {rows.Sum(row => row.Result.Trials):N0}회**를 실행했다. [수치 표](../GameContext/NUMBERS_DRAFT_1.md) · [카드 첫 세트](../GameContext/CARD_SET_1.md)"));
            report.AppendLine();
            AppendMethod(report, cohortCount, trialsPerMember, cohortSeed, battleSeed, combat.Rules, maxCardsPerTrial);
            AppendEnemyAxes(report, rows.Select(row => row.Enemy).Distinct());
            AppendEasyResults(report, rows);
            AppendCardResults(report, rows, builds, combat.Rules.BossFaceBonus);
            AppendProfiles(report, builds.SelectMany(group => group));
            AppendDiversity(report, rows.Select(row => (row.Enemy, row.Result)));
            AppendFullResults(report, rows);
            return report.ToString();
        }

        private static void AppendMethod(StringBuilder report, int cohortCount, int trialsPerMember, int cohortSeed,
            int battleSeed, CombatRules rules, int maxCardsPerTrial)
        {
            report.AppendLine("## 실험 조건");
            report.AppendLine();
            report.AppendLine(FormattableString.Invariant(
                $"- 조합마다 상점 경로 {cohortCount}개에 전투를 각각 {trialsPerMember}회 실행했다. 상점 시드는 {cohortSeed}, 전투 시드는 {battleSeed}다. 같은 빌드·시점의 레버리지 비교에는 같은 시드를 썼다."));
            report.AppendLine($"- 모든 전투는 체력 {rules.StartingHealth}에서 독립 시작한다. 기본 카드는 상대 챕터 이전 보스 수에 따라 보스당 +{rules.BossFaceBonus}를 적용한다. 보스 행에도 공통 전투 공격·보상을 적용했다. 보스 전용 행동과 연전 체력 이월은 실험 범위 밖이다.");
            report.AppendLine("- 상점 경로는 모드 A의 방문별 독립 예산으로 실제 상점 구매와 리롤을 실행했다. 기본 덱은 기본 카드만 쓰고 균등 개조를 구매한다. 균등 빌드는 총합이 낮은 주사위와 카드 30001·40003에, 집중 빌드는 2번 주사위와 카드 20204·20205·20203·20007에 투자한다(기획 T116 임시안, 구매 카드 공·수 비율은 아래 상점 시점별 표에 있다). 실험 정책은 방문마다 카드 최대 한 장, ID마다 한 장만 산다.");
            report.AppendLine("- 카드는 CARD_SET_1 6-1 순서로 처리한다: 카드가 쓰는 1~k번 주사위만 순서대로 굴리고(굴림 → 예약 보정 → before → 결과 → after → 재사용), 공 주사위는 눈만큼 피해, 수 주사위는 눈만큼 방어도를 바로 낸다. 적의 인력이 0 이하가 되면 남은 주사위는 굴리지 않는다(CARD_SET_1 1·6절).");
            report.AppendLine("- 덱은 실제 게임과 같이 전투 시작 때 전투 시드로 한 번 섞는다. 카드를 내면 남은 손패를 모두 버리고 4장을 새로 뽑는다(시작 덱 6장). 섞기가 첫 굴림보다 먼저 난수를 쓰므로 T105-D 전 결과와 같은 시드로 비교하지 않는다. 손패에서 지불 후 살 수 있는 카드 중 굴림 전 기대 점수(피해 + 방어도 1:1, 기획 T116 임시안)/비용이 가장 큰 카드를 쓴다. 동점은 기대 점수, 낮은 비용, 손패 순서다. 패스는 사용하지 않는다. 안전하게 낼 수 있는 카드가 없으면 결제 사망까지 실제 엔진으로 처리한다.");
            report.AppendLine($"- 받은 피해는 적 공격 합계다. 카드 수는 결제 직후 사망한 제출도 센다. 카드당 피해는 효과가 처리된 카드의 타격 피해 합 평균이며 적을 쓰러뜨린 타격의 초과 피해도 포함한다. 순이익은 종료 체력 − 시작 체력으로, 패배와 0 아래 피해를 포함한다. {maxCardsPerTrial}장 안전 한도와 기대 피해가 0인 정체는 별도 집계한다.");
            report.AppendLine("- P50/P90/P99/최대는 받은 피해의 분위수와 최댓값이다. 피해 구간은 0 / 1–9 / 10–19 / 20–29 / 30+ 순으로 각 구간의 전투 횟수를 표시한다.");
            report.AppendLine();
            report.AppendLine("배치 모드에서 `-executeMethod Game.Editor.CombatBenchmarkMenu.Run`으로 이 문서를 갱신할 수 있다.");
            report.AppendLine();
        }

        /// <summary>N40: 적 행마다 난도 다섯 축의 실제 상수(배율 없음). 강약이 어느 축에서 나는지 비교하는 표.</summary>
        internal static void AppendEnemyAxes(StringBuilder report, IEnumerable<EnemyDefinition> enemies)
        {
            report.AppendLine("## 적 행별 난도 다섯 축");
            report.AppendLine();
            report.AppendLine("행마다 데이터 표의 상수를 그대로 적었다(N40·T92). 1 주사위 수치 = 적 주사위 면, 2 카드 풀 = 적 덱, 3 행동 패턴 = 리필 모양·카드 순서·연쇄·장수 모양, 4 행동 갯수 = 리필 K 값, 5 연속 제출 = 적 턴당 장수. 덱 행이 없는 적은 기존 공격 주사위 값이다.");
            report.AppendLine();
            report.AppendLine("| 진입 순서 | 팩 | 등급 | 보스 | 행 id | 인력 | 1 주사위 수치 | 2 카드 풀 | 3 행동 패턴 | 4 행동 갯수 | 5 연속 제출 |");
            report.AppendLine("| ---: | ---: | --- | ---: | --- | ---: | --- | --- | --- | --- | --- |");
            foreach (var enemy in enemies.OrderBy(enemy => enemy.Chapter).ThenBy(enemy => enemy.Tier).ThenBy(enemy => enemy.Pack).ThenBy(enemy => enemy.BossOf))
            {
                var axes = EnemyAxisSummary.Describe(enemy);
                report.AppendLine($"| {enemy.Chapter} | {PackCell(enemy)} | {Name(enemy.Tier)} | {BossCell(enemy)} | {enemy.Id} | {enemy.Manpower} | {axes.Dice} | {axes.Cards} | {axes.Pattern} | {axes.Count} | {axes.Plays} |");
            }
            report.AppendLine();
        }

        /// <summary>
        /// T95 적 덱 다양성 지표(적 덱 행만, 레버리지 전): 턴당 장수 분포, 전투당 실제 카드 종류 수,
        /// 턴 타격 합 S의 변동계수와 최대 ÷ 평균. 같은 적 행의 모든 조합을 적 턴 수로 가중해 합친다.
        /// </summary>
        internal static void AppendDiversity(StringBuilder report,
            IEnumerable<(EnemyDefinition Enemy, CombatBenchmarkResult Result)> cells)
        {
            var groups = cells.Where(cell => cell.Result.EnemyTurns > 0).GroupBy(cell => cell.Enemy)
                .OrderBy(group => group.Key.Chapter).ThenBy(group => group.Key.Tier).ThenBy(group => group.Key.Pack).ThenBy(group => group.Key.BossOf).ToArray();
            report.AppendLine("## 적 덱 다양성 지표(T95)");
            report.AppendLine();
            if (groups.Length == 0)
            {
                report.AppendLine("적 덱 행이 없어 측정하지 않았다(모든 적이 공격 주사위 행).");
                report.AppendLine();
                return;
            }

            report.AppendLine("| 진입 순서 | 팩 | 등급 | 보스 | 행 id | 적 턴 수 | 1장 | 2장 | 3장 | 4장 | 전투당 카드 종류 | 덱 고유 수 | S 변동계수 | 최대 S ÷ 평균 S |");
            report.AppendLine("| ---: | ---: | --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var group in groups)
            {
                var enemy = group.Key;
                double turns = group.Sum(cell => (double)cell.Result.EnemyTurns);
                double Weighted(Func<CombatBenchmarkResult, double> value) =>
                    group.Sum(cell => value(cell.Result) * cell.Result.EnemyTurns) / turns;
                var shares = Enumerable.Range(1, 4).Select(count => Weighted(result => result.EnemyTurnCardShare[count])).ToArray();
                int unique = enemy.Deck.CardIds.Distinct(StringComparer.Ordinal).Count();
                report.AppendLine(FormattableString.Invariant(
                    $"| {enemy.Chapter} | {PackCell(enemy)} | {Name(enemy.Tier)} | {BossCell(enemy)} | {enemy.Id} | {turns:N0} | {shares[0]:P1} | {shares[1]:P1} | {shares[2]:P1} | {shares[3]:P1} | {Weighted(result => result.MeanDistinctEnemyCards):F2} | {unique} | {Weighted(result => result.TurnHitCv):F2} | {Weighted(result => result.MaxOverMeanTurnHit):F2} |"));
            }
            report.AppendLine();
        }

        private static void AppendEasyResults(StringBuilder report, IReadOnlyList<CombatBenchmarkRow> rows)
        {
            report.AppendLine("## 쉬움 전투와 레버리지 5.0");
            report.AppendLine();
            // 같은 진입 순서·등급에 팩 1~3 행이 셋이므로 팩을 키에 넣는다(N40-LIVE). 키에 없으면 한 그룹에 L 5.0 행이 여럿이라 Single이 던진다.
            var groups = rows.Where(row => row.Enemy.Tier == EnemyTier.Easy)
                .GroupBy(row => (row.Enemy.Chapter, row.Enemy.Pack, row.Checkpoint, row.Archetype))
                .OrderBy(group => group.Key.Chapter).ThenBy(group => group.Key.Pack).ThenBy(group => group.Key.Checkpoint).ThenBy(group => group.Key.Archetype)
                .ToArray();
            int bestByNet = groups.Count(group =>
                group.Single(row => row.LeverageTenths == 50).Result.MeanNetHealthDelta >=
                group.Max(row => row.Result.MeanNetHealthDelta));
            int sameWin = groups.Count(group =>
                group.Single(row => row.LeverageTenths == 50).Result.Wins == group.Max(row => row.Result.Wins));
            report.AppendLine($"레버리지 5.0이 평균 순이익 최대인 조합은 **{bestByNet}/{groups.Length}개**, 최고 승리 횟수와 같은 조합은 **{sameWin}/{groups.Length}개**였다.");
            report.AppendLine();
            report.AppendLine("| 챕터 | 팩 | 상점 | 덱 | 1.0 승률 | 1.0 피해 | 1.0 순익 | 5.0 승률 | 5.0 피해 | 5.0 순익 | 순익 최대 L |");
            report.AppendLine("| ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var group in groups)
            {
                var low = group.Single(row => row.LeverageTenths == 10).Result;
                var high = group.Single(row => row.LeverageTenths == 50).Result;
                var best = group.OrderByDescending(row => row.Result.MeanNetHealthDelta).ThenBy(row => row.LeverageTenths).First();
                report.AppendLine(FormattableString.Invariant(
                    $"| {group.Key.Chapter} | {(group.Key.Pack > 0 ? group.Key.Pack.ToString() : "—")} | {group.Key.Checkpoint} | {Name(group.Key.Archetype)} | {WinRate(low):P1} | {low.MeanIncomingDamage:F2} | {low.MeanNetHealthDelta:F2} | {WinRate(high):P1} | {high.MeanIncomingDamage:F2} | {high.MeanNetHealthDelta:F2} | {best.LeverageTenths / 10m:F1} |"));
            }
            report.AppendLine();
        }

        private static void AppendCardResults(StringBuilder report, IReadOnlyList<CombatBenchmarkRow> rows,
            ILookup<(int Visits, CombatBuildArchetype Archetype), CombatBuildSnapshot> builds, int bonusPerBoss)
        {
            report.AppendLine("## A-7 카드 피해와 두 장 이내 처치");
            report.AppendLine();
            report.AppendLine("레버리지 2.0, 챕터 2는 상점 6회 뒤, 챕터 3은 상점 12회 뒤를 사용했다. 기본 대비는 같은 적을 상대한 기본 카드 빌드와의 비교다. 모형식 대비는 같은 실험 빌드의 1번 주사위 평균에 보스 강화를 더한 뒤 1.5를 곱한 비교값을 분모로 썼다. 두 장 이내 승리율의 분모는 패배를 포함한 전체 전투다.");
            var groups = rows.Where(row => row.Enemy.Chapter >= 2 && row.Enemy.Tier != EnemyTier.Boss &&
                    row.LeverageTenths == 20 && row.Checkpoint == (row.Enemy.Chapter - 1) * 6)
                .GroupBy(row => row.Enemy.Id).OrderBy(group => group.First().Enemy.Chapter)
                .ThenBy(group => group.First().Enemy.Tier).ThenBy(group => group.First().Enemy.Pack).ToArray();
            var upgraded = groups.SelectMany(group => group).Where(row => row.Archetype != CombatBuildArchetype.BasicOnly).ToArray();
            var modelRatios = upgraded.Select(row =>
                (Damage: row.Result.MeanCardDamage, Model: ModelDamage(row, builds, bonusPerBoss)))
                .Where(result => result.Model > 0).Select(result => result.Damage / result.Model).ToArray();
            if (modelRatios.Length > 0)
            {
                report.AppendLine(FormattableString.Invariant(
                    $"균등·집중 빌드의 실제 제출 장당 피해는 모형식의 **{modelRatios.Min():F2}–{modelRatios.Max():F2}배**였다. 두 장 이내 승리율은 최대 **{upgraded.Max(row => (double)row.Result.WinWithinTwoCards / row.Result.Trials):P1}**였다."));
            }
            report.AppendLine();
            report.AppendLine("| 챕터 | 팩 | 적 | 덱 | 승률 | 카드당 피해 | 기본 대비 | 모형식 대비 | 평균 제출 | 두 장 이내 승리 |");
            report.AppendLine("| ---: | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var group in groups)
            {
                double baseDamage = group.Single(row => row.Archetype == CombatBuildArchetype.BasicOnly).Result.MeanCardDamage;
                foreach (var row in group.OrderBy(item => item.Archetype))
                {
                    var value = row.Result;
                    string ratio = baseDamage > 0 ? FormattableString.Invariant($"{value.MeanCardDamage / baseDamage:F2}×") : "—";
                    double model = ModelDamage(row, builds, bonusPerBoss);
                    string modelRatio = model > 0 ? FormattableString.Invariant($"{value.MeanCardDamage / model:F2}×") : "—";
                    report.AppendLine(FormattableString.Invariant(
                        $"| {row.Enemy.Chapter} | {PackCell(row.Enemy)} | {Name(row.Enemy.Tier)} | {Name(row.Archetype)} | {WinRate(value):P1} | {value.MeanCardDamage:F2} | {ratio} | {modelRatio} | {value.MeanCardsSubmitted:F2} | {(double)value.WinWithinTwoCards / value.Trials:P1} |"));
                }
            }
            report.AppendLine();
        }

        private static double ModelDamage(CombatBenchmarkRow row,
            ILookup<(int Visits, CombatBuildArchetype Archetype), CombatBuildSnapshot> builds, int bonusPerBoss)
        {
            double firstDieMean = builds[(row.Checkpoint, row.Archetype)].Average(snapshot =>
                (double)snapshot.Dice[0].Total / snapshot.Dice[0].Faces.Count);
            return (firstDieMean + (row.Enemy.Chapter - 1) * bonusPerBoss) * 1.5;
        }

        private static void AppendProfiles(StringBuilder report, IEnumerable<CombatBuildSnapshot> snapshots)
        {
            report.AppendLine("## 상점 시점별 덱·주사위 상태");
            report.AppendLine();
            report.AppendLine("구매 카드의 공·수는 구매한 카드(기본 카드 제외)의 주사위 종류 수다(공 = 피해 주사위, 수 = 방어도 주사위). 수 비율은 수 주사위 ÷ 전체 주사위, 수 포함 카드는 수 주사위가 하나라도 있는 구매 카드의 비율이다.");
            report.AppendLine();
            report.AppendLine("| 상점 | 덱 | 덱 장수 평균 | 주사위 1·2·3·4번 눈 평균 | 구매 카드 ID(경로 전체 장수) | 구매 카드 공·수 주사위 | 수 비율 | 수 포함 카드 |");
            report.AppendLine("| ---: | --- | ---: | --- | --- | --- | ---: | ---: |");
            foreach (var group in snapshots.GroupBy(snapshot => (snapshot.Visits, snapshot.Archetype))
                         .OrderBy(group => group.Key.Visits).ThenBy(group => group.Key.Archetype))
            {
                var diceMeans = string.Join(" / ", Enumerable.Range(0, 4).Select(index =>
                    FormattableString.Invariant($"{group.Average(snapshot => (double)snapshot.Dice[index].Total / snapshot.Dice[index].Faces.Count):F2}")));
                var bought = group.SelectMany(snapshot => snapshot.Deck).Where(card => !card.IsBasic).ToArray();
                var purchased = bought.GroupBy(card => card.Id).OrderBy(cards => cards.Key, StringComparer.Ordinal)
                    .Select(cards => $"{cards.Key}×{cards.Count()}").ToArray();
                string cardsInDecks = purchased.Length == 0 ? "—" : string.Join(", ", purchased);
                int attackDice = bought.Sum(card => card.Dice.Count(die => die.Kind == CardDieKind.Attack));
                int guardDice = bought.Sum(card => card.Dice.Count(die => die.Kind == CardDieKind.Guard));
                string kinds = bought.Length == 0 ? "—" : $"공 {attackDice} : 수 {guardDice}";
                string guardShare = bought.Length == 0 ? "—" : FormattableString.Invariant($"{(double)guardDice / (attackDice + guardDice):P1}");
                string guardCards = bought.Length == 0 ? "—" : FormattableString.Invariant(
                    $"{(double)bought.Count(card => card.Dice.Any(die => die.Kind == CardDieKind.Guard)) / bought.Length:P1}");
                report.AppendLine(FormattableString.Invariant(
                    $"| {group.Key.Visits} | {Name(group.Key.Archetype)} | {group.Average(snapshot => snapshot.Deck.Count):F2} | {diceMeans} | {cardsInDecks} | {kinds} | {guardShare} | {guardCards} |"));
            }
            report.AppendLine();
        }

        private static void AppendFullResults(StringBuilder report, IReadOnlyList<CombatBenchmarkRow> rows)
        {
            report.AppendLine("## 조합별 전체 결과");
            report.AppendLine();
            report.AppendLine($"안전 한도 도달 {rows.Sum(row => row.Result.Capped)}회, 기대 피해 0 정체 {rows.Sum(row => row.Result.Stalled)}회다.");
            report.AppendLine();
            foreach (var group in rows.GroupBy(row => row.Enemy.Id)
                         .OrderBy(group => group.First().Enemy.Chapter).ThenBy(group => group.First().Enemy.Tier).ThenBy(group => group.First().Enemy.Pack))
            {
                var enemy = group.First().Enemy;
                var axes = EnemyAxisSummary.Describe(enemy);
                report.AppendLine($"### {RowHeading(enemy)}");
                report.AppendLine();
                report.AppendLine($"인력 {enemy.Manpower} · 1 주사위 {axes.Dice} · 2 카드 풀 {axes.Cards} · 3 패턴 {axes.Pattern} · 4 행동 갯수 {axes.Count} · 5 연속 제출 {axes.Plays}");
                report.AppendLine();
                report.AppendLine("| 상점 | 덱 | L | 승/전체 | 승률 | 받은 피해 평균 | P50/P90/P99/최대 | 피해 구간별 횟수 | 제출 평균 | 카드당 피해 | 평균 순익 |");
                report.AppendLine("| ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
                foreach (var row in group.OrderBy(item => item.Checkpoint).ThenBy(item => item.Archetype).ThenBy(item => item.LeverageTenths))
                {
                    var value = row.Result;
                    report.AppendLine(FormattableString.Invariant(
                        $"| {row.Checkpoint} | {Name(row.Archetype)} | {row.LeverageTenths / 10m:F1} | {value.Wins}/{value.Trials} | {WinRate(value):P1} | {value.MeanIncomingDamage:F2} | {value.IncomingDamageP50}/{value.IncomingDamageP90}/{value.IncomingDamageP99}/{value.MaxIncomingDamage} | {string.Join("/", value.IncomingDamageBands)} | {value.MeanCardsSubmitted:F2} | {value.MeanCardDamage:F2} | {value.MeanNetHealthDelta:F2} |"));
                }
                report.AppendLine();
            }
        }

        private static double WinRate(CombatBenchmarkResult result) => (double)result.Wins / result.Trials;

        /// <summary>표의 「팩」 열: 새 풀 행은 팩 번호(보스 행은 보스 번호와 같다), 팩을 가리지 않는 옛 행은 —.</summary>
        private static string PackCell(EnemyDefinition enemy) => enemy.Pack > 0 ? enemy.Pack.ToString() : "—";

        /// <summary>표의 「보스」 열: 보스 행은 어느 챕터의 보스인가(BossOf), 그 밖은 —.</summary>
        private static string BossCell(EnemyDefinition enemy) =>
            enemy.Tier == EnemyTier.Boss ? enemy.BossOf.ToString() : "—";

        /// <summary>행별 전체 결과의 머리: 보스는 진입 순서와 보스 정체(팩)를 둘 다 글로 보인다.</summary>
        private static string RowHeading(EnemyDefinition enemy) => enemy.Tier == EnemyTier.Boss
            ? $"진입 순서 {enemy.Chapter} · 보스 {enemy.BossOf}(팩 {enemy.BossOf}) · {enemy.Id}"
            : enemy.Pack > 0
                ? $"진입 순서 {enemy.Chapter} · 팩 {enemy.Pack} · {Name(enemy.Tier)} · {enemy.Id}"
                : $"진입 순서 {enemy.Chapter} · {Name(enemy.Tier)} · {enemy.Id}";

        private static string Name(CombatBuildArchetype archetype) => archetype switch
        {
            CombatBuildArchetype.BasicOnly => "기본",
            CombatBuildArchetype.Equal => "균등",
            CombatBuildArchetype.Focused => "집중",
            _ => throw new ArgumentOutOfRangeException(nameof(archetype))
        };

        private static string Name(EnemyTier tier) => tier switch
        {
            EnemyTier.Easy => "쉬움",
            EnemyTier.Medium => "중간",
            EnemyTier.Hard => "어려움",
            EnemyTier.Elite => "엘리트",
            EnemyTier.Boss => "보스",
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };
    }
}
