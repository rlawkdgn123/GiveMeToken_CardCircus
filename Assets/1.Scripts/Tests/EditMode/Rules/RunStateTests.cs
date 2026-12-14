using System;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class RunStateTests
    {
        [Test]
        public void BuyingRepeatedOffersSpendsHealthAndAddsDistinctPlayableCopiesToTheNextBattle()
        {
            var balance = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            var run = new RunState(balance, StartingDice());
            WinBattle(run);
            run.OpenShop(shop, 1, new Random(19), new ZeroRandom());

            int initialDeckCount = run.Deck.Count;
            var first = run.CardOffers[0];
            var second = run.CardOffers[1];
            var unusedOffer = run.CardOffers[2];
            Assert.That(first.Product.Card.Id, Is.EqualTo("N1"));
            Assert.That(second.Product.Card, Is.SameAs(first.Product.Card));
            BigInteger healthBeforePurchase = run.Health;

            Assert.That(run.TryPurchaseCard(first, out var firstReceipt), Is.True);
            Assert.That(firstReceipt.Card, Is.SameAs(first.Product.Card));
            Assert.That(firstReceipt.Cost, Is.EqualTo(6));
            Assert.That(run.Health, Is.EqualTo(healthBeforePurchase - firstReceipt.Cost));
            Assert.That(run.TryPurchaseCard(first, out _), Is.False);
            Assert.That(run.Health, Is.EqualTo(firstReceipt.RemainingBalance));
            Assert.That(run.Deck.Count, Is.EqualTo(initialDeckCount + 1));

            Assert.That(run.TryPurchaseCard(second, out var secondReceipt), Is.True);
            Assert.That(secondReceipt.Card, Is.SameAs(firstReceipt.Card));
            Assert.That(run.Deck.Skip(initialDeckCount), Is.EqualTo(new[] { firstReceipt.Card, secondReceipt.Card }));
            var nextBattle = run.StartBattle(Enemy(100), new Random(23), 10);

            Assert.That(nextBattle.PlayerHealth, Is.EqualTo(healthBeforePurchase - firstReceipt.Cost - secondReceipt.Cost));
            Assert.That(run.TryPurchaseCard(unusedOffer, out _), Is.False);
            Assert.That(nextBattle.Hand.All(card => ReferenceEquals(card.Definition, balance.BaseCard)), Is.True);
            nextBattle.PlayCard(0);

            var firstCopy = nextBattle.Hand.Last();
            Assert.That(firstCopy.Definition, Is.SameAs(firstReceipt.Card));
            Assert.That(nextBattle.PreviewCard(nextBattle.Hand.Count - 1).HasSupportedEffect, Is.True);
            var attack = nextBattle.PlayCard(nextBattle.Hand.Count - 1);

            var secondCopy = nextBattle.Hand.Last();
            Assert.That(attack.Card, Is.SameAs(firstCopy));
            Assert.That(attack.CardDamage, Is.EqualTo(new BigInteger(6)));
            Assert.That(attack.PaidCost, Is.EqualTo(3));
            Assert.That(secondCopy.Definition, Is.SameAs(secondReceipt.Card));
            Assert.That(secondCopy.InstanceId, Is.Not.EqualTo(firstCopy.InstanceId));
            Assert.That(run.Health, Is.EqualTo(nextBattle.PlayerHealth));
        }

        [Test]
        public void RerollOnlySpendsItsFeeAndStaleOfferCannotAlterDeckOrHealth()
        {
            var run = new RunState(CombatDataLoader.LoadDefault(), StartingDice());
            WinBattle(run);
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            run.OpenShop(shop, 1, new Random(19), new ZeroRandom());
            var staleOffer = run.CardOffers[0];
            var deck = run.Deck.ToArray();
            BigInteger health = run.Health;

            Assert.That(run.TryReroll(out var remainingHealth), Is.True);
            Assert.That(remainingHealth, Is.EqualTo(health - shop.RerollPriceStep));
            Assert.That(run.Health, Is.EqualTo(remainingHealth));
            Assert.That(run.CardOffers[0], Is.Not.SameAs(staleOffer));
            Assert.That(run.TryPurchaseCard(staleOffer, out _), Is.False);
            Assert.That(run.Deck, Is.EqualTo(deck));
            Assert.That(run.Health, Is.EqualTo(remainingHealth));
        }

        [Test]
        public void UnaffordableCardAndRerollLeaveCurrentOffersDeckAndHealthUntouched()
        {
            var run = new RunState(CombatDataLoader.LoadDefault(), StartingDice());
            WinBattle(run);
            BigInteger health = run.Health;
            int unaffordableCost = (int)health + 1;
            run.OpenShop(FixtureShop(unaffordableCost, unaffordableCost), 1, new Random(19), new ZeroRandom());
            var offers = run.CardOffers.ToArray();
            var deck = run.Deck.ToArray();

            Assert.That(run.TryPurchaseCard(offers[0], out _), Is.False);
            Assert.That(run.TryReroll(out var remainingHealth), Is.False);
            Assert.That(remainingHealth, Is.EqualTo(health));
            Assert.That(run.Health, Is.EqualTo(health));
            Assert.That(run.Deck, Is.EqualTo(deck));
            Assert.That(run.CardOffers, Is.EqualTo(offers));
            Assert.That(offers[0].IsAvailable, Is.True);
            Assert.That(offers[0].IsSold, Is.False);
        }

        [Test]
        public void ExactPricePurchaseAddsTheCardButLeavesNoHealthForAnotherBattle()
        {
            var run = new RunState(CombatDataLoader.LoadDefault(), StartingDice());
            WinBattle(run);
            int cost = (int)run.Health;
            int deckCount = run.Deck.Count;
            run.OpenShop(FixtureShop(cost, 3), 1, new Random(19), new ZeroRandom());

            Assert.That(run.TryPurchaseCard(run.CardOffers[0], out var receipt), Is.True);
            Assert.That(run.Deck.Count, Is.EqualTo(deckCount + 1));
            Assert.That(run.Deck.Last(), Is.SameAs(receipt.Card));
            Assert.That(run.Health, Is.EqualTo(BigInteger.Zero));
            Assert.That(run.TryPurchaseCard(run.CardOffers[1], out _), Is.False);
            Assert.That(run.TryReroll(out _), Is.False);
            Assert.Throws<InvalidOperationException>(() => run.StartBattle(Enemy(1), new Random(23), 10));
        }

        [Test]
        public void ShopOpensOnlyAfterNonBossVictoryAndMustOpenBeforeTheNextBattle()
        {
            var run = new RunState(CombatDataLoader.LoadDefault(), StartingDice());
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            Assert.Throws<InvalidOperationException>(() => run.OpenShop(shop, 1, new Random(19)));

            var battle = run.StartBattle(Enemy(1), new Random(23), 10);
            Assert.Throws<InvalidOperationException>(() => run.OpenShop(shop, 1, new Random(19)));
            battle.PlayCard(0);
            Assert.Throws<InvalidOperationException>(() => run.StartBattle(Enemy(1), new Random(23), 10));

            run.OpenShop(shop, 1, new Random(19));
            var boss = run.StartBattle(Enemy(1, EnemyTier.Boss), new Random(23), 10);
            boss.PlayCard(0);
            Assert.That(boss.Status, Is.EqualTo(BattleStatus.Won));
            Assert.Throws<InvalidOperationException>(() => run.OpenShop(shop, 2, new Random(19)));
        }

        private static void WinBattle(RunState run)
        {
            var battle = run.StartBattle(Enemy(1), new Random(23), 10);
            battle.PlayCard(0);
            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(run.Health, Is.EqualTo(battle.PlayerHealth));
        }

        private static EnemyDefinition Enemy(int manpower, EnemyTier tier = EnemyTier.Easy) =>
            new EnemyDefinition("run-test-enemy", 1, tier, manpower, 20, 1, new[] { 1, 1, 1, 1, 1, 1 });

        private static SixSidedDie[] StartingDice() =>
            new[] { 1, 3, 2, 5 }.Select(face => new SixSidedDie(Enumerable.Repeat(face, SixSidedDie.FaceCount))).ToArray();

        private static ShopSettings FixtureShop(int cardPrice, int rerollPrice)
        {
            var card = new CardDefinition("shop-fixture", 3, null, null, null,
                new CardDamageDefinition(new[] { 1 }, 1, 1));
            var cards = new ShopCardSettings(3, cardPrice, cardPrice, new[] { new ShopCardProduct(card, ShopCardTier.Normal) });
            return new ShopSettings(6, 5, 1, rerollPrice, 1, 1, new[] { new ShopProduct(1, ShopTier.Low) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, cards);
        }

        private sealed class ZeroRandom : Random
        {
            public override int Next(int maxValue) => 0;
        }
    }
}
