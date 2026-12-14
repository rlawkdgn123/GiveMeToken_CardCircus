using System;
using System.Globalization;
using System.Linq;
using Game.App.Simulation;
using Game.Data.Combat;
using Game.Data.Simulation;
using UnityEditor;

namespace Game.Editor
{
    public static class BalanceSimulationMenu
    {
        [MenuItem("CardCircus/Simulate Shop Baseline")]
        public static void RunBaseline()
        {
            var data = SimulationDataLoader.LoadDefault();
            var combat = CombatDataLoader.LoadDefault();
            var simulation = new BalanceSimulation(data.Settings);
            var initialDice = data.StartingDice("basic");
            const string incomeProfile = "L2.0-S1.5";
            const int seed = 0;

            foreach (SimulationMode mode in Enum.GetValues(typeof(SimulationMode)))
            foreach (InvestmentStrategy strategy in Enum.GetValues(typeof(InvestmentStrategy)))
            {
                var run = simulation.Run(mode, strategy, seed, initialDice, combat.Rules.StartingHealth,
                    (visit, _) => data.ProjectedIncome(incomeProfile, visit));
                var checkpointVisits = run.Visits.Where(visit => visit.Number % data.Settings.Shop.PhaseSize == 0);
                var expectedValues = checkpointVisits.Select(visit =>
                    visit.EndingDice.Sum(die => (double)die.Total / die.Faces.Count).ToString("F2", CultureInfo.InvariantCulture));
                UnityEngine.Debug.Log(FormattableString.Invariant(
                    $"Shop baseline {mode}/{strategy}, seed {seed}: visits {run.Visits.Count}, expected values at checkpoints {string.Join(", ", expectedValues)}, final health {run.FinalHealth}."));
            }
        }
    }
}
