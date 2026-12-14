using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class CardSetIntegrationTests
    {
        [TestCase("N1", 1, 3, 2, 5, 1, 6, 2, 5, 6, 3)]
        [TestCase("N2", 0, 3, 2, 5, 0, 6, 2, 5, 6, 3)]
        [TestCase("N3", 1, 2, 3, 4, 1, 2, 6, 4, 6, 3)]
        [TestCase("N4", 1, 2, 3, 4, 1, 2, 3, 8, 8, 3)]
        [TestCase("N5", 5, 2, 3, 4, 10, 2, 3, 4, 10, 3)]
        [TestCase("N6", 1, 4, 3, 5, 1, 8, 3, 5, 8, 3)]
        [TestCase("N7", 1, 2, 3, 5, 1, 2, 3, 5, 5, 3)]
        [TestCase("S1", 1, 2, 3, 4, 1, 4, 6, 8, 11, 4)]
        [TestCase("S2", 1, 3, 4, 4, 1, 6, 4, 8, 10, 4)]
        [TestCase("S3", 1, 3, 4, 5, 1, 6, 4, 5, 7, 4)]
        public void CatalogCardPlaysThroughCombat(string id, int first, int second, int third, int fourth,
            int adjustedFirst, int adjustedSecond, int adjustedThird, int adjustedFourth, int damage, int cost)
        {
            var card = SimulationDataLoader.LoadDefault().Settings.Shop.Cards.Products.Single(product => product.Card.Id == id).Card;
            var raw = new[] { first, second, third, fourth };
            var adjusted = new[] { adjustedFirst, adjustedSecond, adjustedThird, adjustedFourth };
            var battle = StartBattle(card, raw);
            var result = battle.PlayCard(0);

            Assert.That(card.Name, Is.Not.EqualTo(id));
            Assert.That(result.PlayerRolls, Is.EqualTo(raw.Select(value => new BigInteger(value))));
            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(adjusted.Select(value => new BigInteger(value))));
            Assert.That(result.PaidCost, Is.EqualTo(cost));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(damage)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(30 - cost)));
        }

        [TestCase("N1", 2, 3, 4, 5, 3)]
        [TestCase("N2", 1, 3, 4, 5, 3)]
        [TestCase("S1", 2, 2, 3, 4, 6)]
        [TestCase("S2", 2, 3, 3, 4, 5)]
        public void UnmetConditionsLeaveRollsUnchanged(string id, int first, int second, int third, int fourth, int damage)
        {
            var card = SimulationDataLoader.LoadDefault().Settings.Shop.Cards.Products.Single(product => product.Card.Id == id).Card;
            var battle = StartBattle(card, new[] { first, second, third, fourth });
            var result = battle.PlayCard(0);

            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(result.PlayerRolls));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(damage)));
        }

        [Test]
        public void ShopOffersRealCatalogCardsAndReceiptSuppliesThePlayableDefinition()
        {
            var data = SimulationDataLoader.LoadDefault();
            var settings = data.Settings.Shop;
            Assert.That(settings.Cards.Products.Count(product => product.Tier == ShopCardTier.Normal), Is.EqualTo(7));
            Assert.That(settings.Cards.Products.Count(product => product.Tier == ShopCardTier.Strong), Is.EqualTo(3));

            var shop = new ShopState(settings, 1, data.StartingDice("basic"), new Random(25));
            var offer = shop.CardOffers.First();
            Assert.That(shop.TryPurchaseCard(offer, 10, out var receipt), Is.True);
            Assert.That(receipt.Card, Is.SameAs(offer.Product.Card));
            Assert.That(receipt.Cost, Is.EqualTo(offer.Product.Tier == ShopCardTier.Normal ? 6 : 10));

            var battle = StartBattle(receipt.Card, new[] { 1, 2, 3, 4 });
            Assert.That(battle.PlayCard(0).Card.Definition, Is.SameAs(receipt.Card));
        }

        private static BattleState StartBattle(CardDefinition card, int[] raw)
        {
            var combat = CombatDataLoader.LoadDefault();
            var dice = raw.Select(value => new SixSidedDie(Enumerable.Repeat(value, 6)));
            var deck = new[] { card, combat.BaseCard, combat.BaseCard, combat.BaseCard };
            return BattleState.Start(combat, combat.Enemies.Get(3, EnemyTier.Elite), dice, new Random(31),
                leverageTenths: 10, baseCardFaceBonus: 8, deck: deck);
        }
    }
}
