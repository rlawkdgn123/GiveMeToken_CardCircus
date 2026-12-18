using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Shop;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class SimulationTests
    {
        [Test]
        public void IndependentBudgetsFollowTheVisitScheduleAndSeedReproducesPurchases()
        {
            var data = SimulationDataLoader.LoadDefault();
            var simulation = new BalanceSimulation(data.Settings);
            var dice = data.StartingDice("basic");
            var run = simulation.Run(SimulationMode.IndependentBudgets, InvestmentStrategy.Equal, 413, dice, 30);
            var replay = simulation.Run(SimulationMode.IndependentBudgets, InvestmentStrategy.Equal, 413, dice, 30);

            Assert.That(data.Settings.Shop.Products.Select(product => product.Id), Is.EqualTo(Enumerable.Range(1, 64)));
            Assert.That(data.Settings.Shop.PhaseSize, Is.EqualTo(6));
            Assert.That(run.Visits.Count, Is.EqualTo(18));
            Assert.That(run.Visits.Select(visit => (int)visit.Budget), Is.EqualTo(data.Settings.IndependentBudgets));
            Assert.That(run.Visits.Sum(visit => (int)visit.Budget), Is.EqualTo(195));
            Assert.That(run.FinalHealth, Is.Null);
            Assert.That(run.TotalExpectedValue, Is.GreaterThan(14));
            Assert.That(run.Visits.Select(visit => visit.Spent), Is.EqualTo(replay.Visits.Select(visit => visit.Spent)));
            Assert.That(run.Visits.SelectMany(visit => visit.Actions).Select(action => action.Kind),
                Is.EqualTo(replay.Visits.SelectMany(visit => visit.Actions).Select(action => action.Kind)));
            Assert.That(run.FinalDice.SelectMany(die => die.Faces), Is.EqualTo(replay.FinalDice.SelectMany(die => die.Faces)));
        }

        [Test]
        public void HealthFlowRetainsTheReserveAndCarriesUnspentHealthIntoTheNextVisit()
        {
            var data = SimulationDataLoader.LoadDefault();
            var combat = CombatDataLoader.LoadDefault();
            var simulation = new BalanceSimulation(data.Settings);
            var run = simulation.Run(SimulationMode.HealthFlow, InvestmentStrategy.FocusOne, 67,
                data.StartingDice("stable"), combat.Rules.StartingHealth,
                (visit, _) => data.ProjectedIncome("L2.0-S1.5", visit));

            Assert.That(run.Visits.Count, Is.EqualTo(18));
            decimal health = combat.Rules.StartingHealth;
            foreach (var visit in run.Visits)
            {
                int reserve = data.Settings.ReserveHealth[data.Settings.Shop.GetPhaseIndex(visit.Number)];
                health += data.ProjectedIncome("L2.0-S1.5", visit.Number);
                Assert.That(visit.HealthBeforeShopping, Is.EqualTo(health));
                Assert.That(visit.Budget, Is.EqualTo(new BigInteger(System.Math.Max(0, health - reserve))));
                health -= (decimal)visit.Spent;
                Assert.That(visit.EndingHealth, Is.EqualTo(health));
            }
            Assert.That(run.FinalHealth, Is.EqualTo(health));
            Assert.That(run.Visits.SelectMany(visit => visit.Actions)
                .Where(action => action.PurchaseResult != null)
                .Select(action => action.PurchaseResult.Option.TargetIndex).Distinct().Count(), Is.EqualTo(1));
        }

        [Test]
        public void DefaultShopDisplaysThreePricedCardsAlongsideTheSixDiceOffers()
        {
            var data = SimulationDataLoader.LoadDefault();
            var run = new BalanceSimulation(data.Settings).Run(SimulationMode.IndependentBudgets,
                InvestmentStrategy.Equal, 413, data.StartingDice("basic"), 30);
            var displays = run.Visits.SelectMany(visit => visit.Actions)
                .Where(action => action.Kind != SimulationActionKind.Purchase).ToArray();

            var tiers = data.Settings.Shop.Cards.Products.ToDictionary(product => product.Card.Id, product => product.Tier);

            Assert.That(data.Settings.Shop.TotalSlotCount, Is.EqualTo(9));
            Assert.That(data.Settings.Shop.Cards.NormalPrice, Is.EqualTo(6));
            Assert.That(data.Settings.Shop.Cards.StrongPrice, Is.EqualTo(10));
            Assert.That(displays, Is.Not.Empty);
            foreach (var display in displays)
            {
                Assert.That(display.Offers.Count, Is.EqualTo(6));
                Assert.That(display.Cards.Count, Is.EqualTo(3));
                Assert.That(display.Cards.All(card => card.CardId != null &&
                    card.Cost == (tiers[card.CardId] == ShopCardTier.Normal ? 6 : 10)), Is.True);
            }
        }

        [Test]
        public void ReachingZeroHealthEndsTheRunBeforeAVisit()
        {
            var data = SimulationDataLoader.LoadDefault();
            var run = new BalanceSimulation(data.Settings).Run(SimulationMode.HealthFlow, InvestmentStrategy.Random,
                31, data.StartingDice("gamble"), 30, (_, _) => -30);

            Assert.That(run.FinalHealth, Is.EqualTo(0m));
            Assert.That(run.Visits, Is.Empty);
            Assert.That(run.TotalExpectedValue, Is.EqualTo(14));
        }
    }
}
