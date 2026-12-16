using System;
using System.IO;
using System.Linq;
using System.Text;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Data.Combat;
using Game.Data.Events;
using Game.Data.Simulation;
using UnityEditor;

namespace Game.Editor
{
    public static class BossEventBenchmarkMenu
    {
        private const int CohortCount = 8;
        private const int Trials = CohortCount * 64;
        private const int CohortSeed = 20261214;
        private const int BattleSeed = 138149;
        private static readonly int[] BossStartingHealth = { 60, 100, 160 };
        private static readonly int[] BossLeverage = { 20, 50 };

        [MenuItem("CardCircus/Run Boss and Event Benchmark")]
        public static void Run()
        {
            var combat = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault();
            var events = EventDataLoader.LoadDefault();
            var builds = new CombatBuildGenerator(shop.Settings, combat)
                .GenerateCohort(CohortSeed, CohortCount, shop.StartingDice("basic"))
                .ToLookup(snapshot => (snapshot.Visits, snapshot.Archetype));
            var benchmark = new CombatBenchmark();
            var report = new StringBuilder();
            report.AppendLine("# 보스·이벤트 엔진 검증");
            report.AppendLine();
            report.AppendLine($"각 전투 조건은 상점 경로 {CohortCount}개 × {Trials / CohortCount}전이다. 상점 시드 {CohortSeed}, 전투 시드 {BattleSeed}. 기존 전투 벤치마크의 카드 선택 정책과 모드 A 상점 경로를 사용했다. 카드는 N33 누적 방식(1~k번 주사위만 굴림, 타격마다 내림, 적 사망 시 즉시 종료)으로 처리한다. [규칙과 수치](../GameContext/BOSS_EVENT_1.md) · [기본 실험 조건](COMBAT_BALANCE_REPORT.md)");
            report.AppendLine();
            report.AppendLine("## 보스");
            report.AppendLine();
            report.AppendLine("챕터별 체력 풀 60·100·160, 상점 6·12·18회 뒤의 균등·집중 빌드를 사용했다. 보스의 실전 단계 전환과 앞선 보스 수에 따른 기본 카드 강화는 적용한다. 독립 전투의 시작 재굴림 스택은 0이다.");
            report.AppendLine();
            CombatBenchmarkReport.AppendEnemyAxes(report, combat.Enemies.All.Where(enemy => enemy.Tier == EnemyTier.Boss));
            report.AppendLine("보스는 「팩 보스 × 진입 순서」 9행(T86)이다. 진입 순서 행의 체력 풀·상점 회수를 쓴다.");
            report.AppendLine();
            report.AppendLine("| 진입 순서 | 보스 | 상점 | 빌드 | 시작 체력 | L | 승/전체 | 승률 | 기준 | 판정 | 단계 전환 횟수 | 평균 받은 피해 |");
            report.AppendLine("| ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | --- | --- | ---: | ---: |");
            int bossCells = 0;
            var enemyCards = CombatBenchmarkMenu.CardLookup(shop);
            var diversity = new System.Collections.Generic.List<(EnemyDefinition, CombatBenchmarkResult)>();
            foreach (var boss in combat.Enemies.All.Where(enemy => enemy.Tier == EnemyTier.Boss).OrderBy(enemy => enemy.Chapter).ThenBy(enemy => enemy.BossOf))
            foreach (var archetype in new[] { CombatBuildArchetype.Equal, CombatBuildArchetype.Focused })
            foreach (int leverage in BossLeverage)
            {
                int visits = boss.Chapter * shop.Settings.Shop.PhaseSize;
                int health = BossStartingHealth[boss.Chapter - 1];
                var result = benchmark.Measure(combat, boss, leverage, builds[(visits, archetype)].ToArray(), Trials,
                    BattleSeed, startingHealth: health, enemyCards: enemyCards);
                diversity.Add((boss, result));
                double rate = (double)result.Wins / result.Trials;
                bool met = leverage == 20 ? rate >= 0.60 && rate <= 0.80 : rate <= 0.30;
                string target = leverage == 20 ? "60–80%" : "≤30%";
                report.AppendLine(FormattableString.Invariant(
                    $"| {boss.Chapter} | {boss.BossOf} | {visits} | {Name(archetype)} | {health} | {leverage / 10m:F1} | {result.Wins}/{result.Trials} | {rate:P2} | {target} | {(met ? "충족" : "범위 밖")} | {result.PhaseTransitions} | {result.MeanIncomingDamage:F2} |"));
                bossCells++;
            }

            report.AppendLine();
            CombatBenchmarkReport.AppendDiversity(report, diversity);
            report.AppendLine("## 이벤트 목표");
            report.AppendLine();
            report.AppendLine($"각 챕터 시작 시점(상점 0·6·12회)의 기본·균등·집중 덱으로 챕터 중간 적과 싸운다. 시작 체력 {combat.Rules.StartingHealth}, L={events.LeverageTenths / 10m:F1}, 시작 재굴림 스택 0이다. 목표 달성률의 분모는 전투 전체 횟수다. 목표 판정은 카드 제출·받은 피해·오버킬을 실제 엔진에서 읽는다. 교환 E5는 목표 전투가 없으므로 이 표에서 제외한다.");
            report.AppendLine();
            report.AppendLine("| 챕터 | 상점 | 빌드 | 이벤트 | 선택지 | 승/전체 | 목표 달성/전체 | 목표 달성률 |");
            report.AppendLine("| ---: | ---: | --- | --- | --- | ---: | ---: | ---: |");
            int eventCells = 0;
            foreach (var enemy in combat.Enemies.All.Where(enemy => enemy.Tier == EnemyTier.Medium).OrderBy(enemy => enemy.Chapter))
            foreach (var archetype in (CombatBuildArchetype[])Enum.GetValues(typeof(CombatBuildArchetype)))
            {
                int visits = (enemy.Chapter - 1) * shop.Settings.Shop.PhaseSize;
                var snapshots = builds[(visits, archetype)].ToArray();
                var chapter = events.GetChapter(enemy.Chapter);
                foreach (var definition in events.Events)
                {
                    for (int index = 0; index < definition.Options.Count; index++)
                    {
                        var option = definition.Options[index];
                        if (option.Kind != EventOptionKind.Battle)
                            continue;
                        var result = benchmark.Measure(combat, enemy, events.LeverageTenths, snapshots, Trials, BattleSeed,
                            victoryObjective: battle => EventRules.MeetsGoals(option, chapter, battle.CardsSubmitted,
                                battle.IncomingDamage, battle.DidOverkill), enemyCards: enemyCards);
                        report.AppendLine(FormattableString.Invariant(
                            $"| {enemy.Chapter} | {visits} | {Name(archetype)} | {definition.Id} | {(char)('A' + index)} | {result.Wins}/{result.Trials} | {result.ObjectiveSuccesses}/{result.Trials} | {(double)result.ObjectiveSuccesses / result.Trials:P2} |"));
                        eventCells++;
                    }
                }
            }

            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string output = Path.Combine(project, "Document", "Programming", "BOSS_EVENT_BALANCE_REPORT.md");
            File.WriteAllText(output, report.ToString(), new UTF8Encoding(false));
            UnityEngine.Debug.Log($"Boss and event benchmark completed: {bossCells} boss cells, {eventCells} event cells, {(bossCells + eventCells) * Trials} battles.");
        }

        private static string Name(CombatBuildArchetype archetype) => archetype switch
        {
            CombatBuildArchetype.BasicOnly => "기본",
            CombatBuildArchetype.Equal => "균등",
            CombatBuildArchetype.Focused => "집중",
            _ => throw new ArgumentOutOfRangeException(nameof(archetype))
        };
    }
}
