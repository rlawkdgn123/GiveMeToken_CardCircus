using System;
using System.Linq;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Core.Simulation;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Project.Tests
{
    public sealed class CombatBuildTests
    {
        [Test]
        public void CohortPairsSeedsAcrossArchetypesAndRepeatsExactly()
        {
            var generator = new CombatBuildGenerator(Settings(Enumerable.Repeat(8, 18).ToArray()), Combat());
            var startingDice = StartingDice();
            var cohort = generator.GenerateCohort(1830, 2, startingDice);
            var repeat = generator.GenerateCohort(1830, 2, startingDice);

            Assert.That(cohort.Count, Is.EqualTo(24));
            Assert.That(cohort.Select(build => build.Seed).Distinct().Count(), Is.EqualTo(2));
            foreach (var member in cohort.GroupBy(build => build.Seed))
            {
                Assert.That(member.Select(build => build.Archetype).Distinct().Count(), Is.EqualTo(3));
                foreach (var archetype in member.GroupBy(build => build.Archetype))
                    Assert.That(archetype.Select(build => build.Visits), Is.EqualTo(new[] { 0, 6, 12, 18 }));
            }
            Assert.That(cohort.Select(Fingerprint), Is.EqualTo(repeat.Select(Fingerprint)));
            Assert.That(startingDice.Select(die => die.Total.ToString()), Is.All.EqualTo("21"));
        }

        [Test]
        public void BasicAndFocusedUseDifferentTargetsAndNeverBuyUnlistedCards()
        {
            var budgets = Enumerable.Repeat(8, 18).ToArray();
            var unexpected = new ShopCardProduct(Normal("20000", A(1), A(2)));
            var generator = new CombatBuildGenerator(Settings(budgets, unexpected), Combat());
            var basic = generator.Generate(CombatBuildArchetype.BasicOnly, 314, StartingDice()).Last();
            var focused = generator.Generate(CombatBuildArchetype.Focused, 314, StartingDice()).Last();

            Assert.That(basic.Deck.Select(card => card.Id), Is.EqualTo(new[] { "10000", "10000", "10000", "10100", "10100" }));
            Assert.That(focused.Deck.Select(card => card.Id), Is.EqualTo(basic.Deck.Select(card => card.Id)));
            Assert.That(basic.Dice.All(die => die.Total > 21), Is.True);
            Assert.That(focused.Dice[1].Total > 21, Is.True);
            Assert.That(focused.Dice.Where((_, index) => index != 1).All(die => die.Total == 21), Is.True);
            Assert.That(basic.ModificationSpend + basic.RerollSpend <= budgets.Sum(), Is.True);
            Assert.That(focused.ModificationSpend + focused.RerollSpend <= budgets.Sum(), Is.True);
        }

        [TestCase(CombatBuildArchetype.Equal, "30001")]
        [TestCase(CombatBuildArchetype.Focused, "20204")]
        public void CardPurchasesUseTheSameBudgetAndAppendOnlyTheAllowedCopy(CombatBuildArchetype archetype, string id)
        {
            var product = new ShopCardProduct(Normal(id, A(1), A(2)));
            var budgets = new int[18];
            budgets[0] = 6;
            budgets[1] = 6;
            var generator = new CombatBuildGenerator(Settings(budgets, product), Combat());
            var snapshots = generator.Generate(archetype, 513, StartingDice());
            var last = snapshots.Last();

            Assert.That(snapshots[0].Deck.Count, Is.EqualTo(5));
            Assert.That(last.Deck.Count, Is.EqualTo(6));
            Assert.That(last.Deck[5], Is.SameAs(product.Card));
            Assert.That(last.CardSpend == 6, Is.True);
            Assert.That(last.ModificationSpend > 0, Is.True);
            Assert.That(last.CardSpend + last.ModificationSpend + last.RerollSpend <= 12, Is.True);
        }

        [Test]
        public void UnusedModeABudgetDoesNotCarryToTheNextShop()
        {
            var expensive = new ShopCardProduct(new CardDefinition("40003", CardTier.Strong, 4, 10, true, new[] { A(1), A(2), A(3), A(4) }));
            var budgets = new int[18];
            budgets[0] = 1;
            budgets[1] = 1;
            var generator = new CombatBuildGenerator(Settings(budgets, expensive), Combat());
            var last = generator.Generate(CombatBuildArchetype.Equal, 999, StartingDice()).Last();

            Assert.That(last.CardSpend.IsZero && last.ModificationSpend.IsZero && last.RerollSpend.IsZero, Is.True);
            Assert.That(last.Dice.All(die => die.Total == 21), Is.True);
        }

        private static string Fingerprint(CombatBuildSnapshot snapshot) =>
            $"{snapshot.Seed}/{snapshot.Archetype}/{snapshot.Visits}/{snapshot.CardSpend}/" +
            $"{snapshot.ModificationSpend}/{snapshot.RerollSpend}/" +
            string.Join("|", snapshot.Dice.Select(die => string.Join(",", die.Faces))) +
            "/" + string.Join(",", snapshot.Deck.Select(card => card.Id));

        private static SixSidedDie[] StartingDice() =>
            Enumerable.Repeat(new SixSidedDie(1, 2, 3, 4, 5, 6), CardEvaluator.DiceCount).ToArray();

        private static CombatData Combat()
        {
            var enemies = Enumerable.Range(0, 5).Select(index => new EnemyDefinition($"enemy-{index}", 1,
                (EnemyTier)index, 12, 2, 1, new[] { 1, 1, 2, 2, 3, 3 }));
            var catalog = new EnemyCatalog(enemies, new[] { EnemyTier.Easy });
            return new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), catalog, new[] { C10000(), C10100() },
                new BattleSetup(new[] { "10000", "10000", "10000", "10100", "10100" }, 4));
        }

        private static SimulationSettings Settings(int[] budgets, params ShopCardProduct[] cards)
        {
            var shop = new ShopSettings(6, 0, 1, 3, 0, 0, new[] { new ShopProduct(1, ShopTier.Low) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 },
                new[] { new[] { 60, 30, 10 }, new[] { 40, 40, 20 }, new[] { 25, 45, 30 } },
                new ShopCardSettings(3, 6, 10, cards, 80, 20));
            return new SimulationSettings(shop, budgets, new[] { 15, 25, 40 });
        }
    }
}
