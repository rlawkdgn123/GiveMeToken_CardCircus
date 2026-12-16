using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Data.Combat;
using Game.Data.Simulation;
using UnityEditor;

namespace Game.Editor
{
    public static class CombatBenchmarkMenu
    {
        private const int CohortCount = 8;
        private const int TrialsPerMember = 64;
        private const int CohortSeed = 20261214;
        private const int BattleSeed = 138149;
        private const int MaxCardsPerTrial = 2000;
        private static readonly int[] Checkpoints = { 0, 6, 12, 18 };
        private static readonly int[] LeveragedTenths = { 10, 20, 30, 40, 50 };

        [MenuItem("CardCircus/Run Combat Balance Benchmark")]
        public static void Run()
        {
            var combat = CombatDataLoader.LoadDefault();
            var shopData = SimulationDataLoader.LoadDefault();
            var archetypes = (CombatBuildArchetype[])Enum.GetValues(typeof(CombatBuildArchetype));
            var builds = new CombatBuildGenerator(shopData.Settings, combat)
                .GenerateCohort(CohortSeed, CohortCount, shopData.StartingDice("basic"))
                .ToLookup(snapshot => (snapshot.Visits, snapshot.Archetype));
            var enemies = combat.Enemies.All.OrderBy(enemy => enemy.Chapter).ThenBy(enemy => enemy.Tier).ToArray();
            var results = new List<CombatBenchmarkRow>();
            var benchmark = new CombatBenchmark();

            foreach (int checkpoint in Checkpoints)
            foreach (var archetype in archetypes)
            {
                var snapshots = builds[(checkpoint, archetype)].ToArray();
                if (snapshots.Length != CohortCount)
                    throw new InvalidOperationException($"Expected {CohortCount} snapshots for {archetype}/{checkpoint}.");

                foreach (var enemy in enemies)
                foreach (int leverage in LeveragedTenths)
                {
                    var result = benchmark.Measure(combat, enemy, leverage, snapshots, CohortCount * TrialsPerMember,
                        BattleSeed, maxCardsPerTrial: MaxCardsPerTrial, enemyCards: CardLookup(shopData));
                    results.Add(new CombatBenchmarkRow(enemy, archetype, checkpoint, leverage, result));
                }
            }

            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string output = Path.Combine(project, "Document", "Programming", "COMBAT_BALANCE_REPORT.md");
            // (적 덱 카드 조회는 상점 카드 카탈로그, 기본 카드는 전투가 직접 찾는다)
            var report = CombatBenchmarkReport.Format(results, builds.SelectMany(group => group), CohortCount,
                TrialsPerMember, CohortSeed, BattleSeed, combat, MaxCardsPerTrial);
            File.WriteAllText(output, report, new System.Text.UTF8Encoding(false));
            UnityEngine.Debug.Log($"Combat benchmark: {results.Count} cells, {results.Sum(row => row.Result.Trials)} trials. Document/Programming/COMBAT_BALANCE_REPORT.md");
        }

        /// <summary>적 덱(N40) 카드 id → 상점 카드 카탈로그의 카드.</summary>
        internal static Func<string, Game.Core.Combat.CardDefinition> CardLookup(Game.Data.Simulation.SimulationData data) =>
            id => data.Settings.Shop.Cards?.Products.FirstOrDefault(product => product.Card.Id == id)?.Card;
    }

    internal sealed class CombatBenchmarkRow
    {
        internal CombatBenchmarkRow(EnemyDefinition enemy, CombatBuildArchetype archetype, int checkpoint,
            int leverageTenths, CombatBenchmarkResult result)
        {
            Enemy = enemy;
            Archetype = archetype;
            Checkpoint = checkpoint;
            LeverageTenths = leverageTenths;
            Result = result;
        }

        internal EnemyDefinition Enemy { get; }
        internal CombatBuildArchetype Archetype { get; }
        internal int Checkpoint { get; }
        internal int LeverageTenths { get; }
        internal CombatBenchmarkResult Result { get; }
    }
}
