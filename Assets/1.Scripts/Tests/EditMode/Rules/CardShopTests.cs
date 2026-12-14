using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class CardShopTests
    {
        [Test]
        public void EmptyCardPoolShowsThreeSlotsAndPreservesTheModificationRandomSequence()
        {
            var emptyCardRow = new ShopCardSettings(3, 6, 10, Array.Empty<ShopCardProduct>(), 80, 20);
            var settings = Settings(emptyCardRow);
            var shop = Open(settings);
            var modificationOnly = Open(Settings());

            Assert.That(settings.SlotCount, Is.EqualTo(6));
            Assert.That(settings.TotalSlotCount, Is.EqualTo(9));
            Assert.That(shop.CardOffers.Select(offer => offer.SlotIndex), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(shop.CardOffers.All(offer => offer.Product == null && !offer.Cost.HasValue
                && !offer.IsAvailable && !offer.IsSold), Is.True);
            Assert.That(shop.TryPurchaseCard(shop.CardOffers[0], 20, out _), Is.False);
            Assert.That(ModificationStock(shop), Is.EqualTo(ModificationStock(modificationOnly)));

            Assert.That(shop.TryReroll(20, out var balance), Is.True);
            Assert.That(modificationOnly.TryReroll(20, out var legacyBalance), Is.True);
            Assert.That(balance == legacyBalance, Is.True);
            Assert.That(ModificationStock(shop), Is.EqualTo(ModificationStock(modificationOnly)));
            Assert.That(shop.CardOffers.Count, Is.EqualTo(3));
            Assert.That(shop.CardOffers.All(offer => !offer.IsAvailable), Is.True);
        }

        [TestCase(ShopCardTier.Normal, 6)]
        [TestCase(ShopCardTier.Strong, 10)]
        public void CardsUseTheirSaleTierAndMayAppearRepeatedlyButBasicCardsAreExcluded(ShopCardTier tier, int price)
        {
            var fixture = new ShopCardProduct(new CardDefinition("fixture", 2), tier);
            var basic = new ShopCardProduct(new CardDefinition("basic", 3), ShopCardTier.Normal, isBasic: true);
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, new[] { basic, fixture })));
            var offer = shop.CardOffers[0];
            var diceBefore = shop.Dice;

            Assert.That(shop.Offers.Count, Is.EqualTo(6));
            Assert.That(shop.CardOffers.Count, Is.EqualTo(3));
            Assert.That(shop.CardOffers.All(item => item.Product == fixture && item.Cost == price && item.IsAvailable),
                Is.True);
            Assert.That(shop.TryPurchaseCard(offer, price - 1, out _), Is.False);
            Assert.That(offer.IsAvailable, Is.True);
            Assert.That(shop.TryPurchaseCard(offer, price, out var receipt), Is.True);
            Assert.That(receipt.Card, Is.SameAs(fixture.Card));
            Assert.That(receipt.Cost, Is.EqualTo(price));
            Assert.That(receipt.RemainingBalance.IsZero, Is.True);
            Assert.That(shop.CardOffers[0], Is.SameAs(offer));
            Assert.That(offer.IsSold, Is.True);
            Assert.That(offer.IsAvailable, Is.False);
            Assert.That(shop.TryPurchaseCard(offer, 20, out _), Is.False);
            Assert.That(shop.CardOffers.Skip(1).All(item => item.IsAvailable), Is.True);
            Assert.That(shop.Dice, Is.SameAs(diceBefore));
        }

        [Test]
        public void RerollReplacesBothRowsForOnePriceAndRejectsPreviousOffers()
        {
            var product = new ShopCardProduct(new CardDefinition("fixture", 2), ShopCardTier.Normal);
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, new[] { product })));
            var originalMods = shop.Offers;
            var originalCards = shop.CardOffers;
            var oldModOption = shop.GetPurchaseOptions()[0];
            Assert.That(shop.TryPurchaseCard(originalCards[0], 10, out _), Is.True);

            Assert.That(shop.TryReroll(2, out var rejectedBalance), Is.False);
            Assert.That(rejectedBalance == 2, Is.True);
            Assert.That(shop.Offers, Is.SameAs(originalMods));
            Assert.That(shop.CardOffers, Is.SameAs(originalCards));

            Assert.That(shop.TryReroll(10, out var balance), Is.True);
            Assert.That(balance == 7 && shop.NextRerollCost == 6, Is.True);
            Assert.That(shop.Offers, Is.Not.SameAs(originalMods));
            Assert.That(shop.CardOffers, Is.Not.SameAs(originalCards));
            Assert.That(shop.Offers.Count + shop.CardOffers.Count, Is.EqualTo(9));
            Assert.That(shop.CardOffers.All(offer => offer.IsAvailable && !offer.IsSold), Is.True);
            Assert.That(shop.TryPurchase(oldModOption, 20, out _), Is.False);
            Assert.That(shop.TryPurchaseCard(originalCards[1], 20, out _), Is.False);
        }

        [TestCase(0)]
        [TestCase(2)]
        public void FatalCardPaymentMatchesPreviewAndDoesNotAwardOrSellTheCard(int shortfall)
        {
            var product = new ShopCardProduct(new CardDefinition("fixture", 2), ShopCardTier.Normal);
            var settings = Settings(new ShopCardSettings(3, 6, 10, new[] { product }));
            var random = new ScriptedCardRandom((1, 0), (1, 0), (1, 0));
            var shop = Open(settings, random, chargeFatalPayments: true);
            var offer = shop.CardOffers[0];
            var balance = offer.Cost.Value - shortfall;
            var foreignOffer = Open(settings).CardOffers[0];

            Assert.That(shop.PreviewCardPurchase(foreignOffer, balance), Is.Null);
            Assert.That(shop.TryPurchaseCard(foreignOffer, balance, out _), Is.False);
            var preview = shop.PreviewCardPurchase(offer, balance);
            Assert.That(preview.HasValue && preview.Value.WouldBeFatal, Is.True);
            Assert.That(preview.Value.HealthAfterPayment == -shortfall, Is.True);
            Assert.That(shop.TryPurchaseCard(offer, balance, out var receipt), Is.True);
            Assert.That(receipt.Completed, Is.False);
            Assert.That(receipt.Card, Is.Null);
            Assert.That(receipt.RemainingBalance == preview.Value.HealthAfterPayment, Is.True);
            Assert.That(shop.CardOffers[0], Is.SameAs(offer));
            Assert.That(offer.IsAvailable && !offer.IsSold, Is.True);
            Assert.That(shop.PreviewCardPurchase(offer, receipt.RemainingBalance), Is.Null);
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void CardSlotsDrawTheConfiguredTierBeforeTheUniformProduct()
        {
            var products = new[]
            {
                new ShopCardProduct(new CardDefinition("normal-a", 3), ShopCardTier.Normal),
                new ShopCardProduct(new CardDefinition("normal-b", 3), ShopCardTier.Normal),
                new ShopCardProduct(new CardDefinition("normal-c", 3), ShopCardTier.Normal),
                new ShopCardProduct(new CardDefinition("strong", 4), ShopCardTier.Strong)
            };
            var cardRandom = new ScriptedCardRandom((100, 79), (3, 2), (100, 80), (1, 0), (100, 0), (3, 0),
                (100, 99), (1, 0), (100, 42), (3, 1), (100, 99), (1, 0));
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, products, 80, 20)), cardRandom);
            var modificationOnly = Open(Settings());

            Assert.That(shop.CardOffers.Select(offer => offer.Product.Card.Id),
                Is.EqualTo(new[] { "normal-c", "strong", "normal-a" }));
            Assert.That(ModificationStock(shop), Is.EqualTo(ModificationStock(modificationOnly)));

            Assert.That(shop.TryReroll(20, out _), Is.True);
            Assert.That(modificationOnly.TryReroll(20, out _), Is.True);
            Assert.That(shop.CardOffers.Select(offer => offer.Product.Card.Id),
                Is.EqualTo(new[] { "strong", "normal-b", "strong" }));
            Assert.That(ModificationStock(shop), Is.EqualTo(ModificationStock(modificationOnly)));
            Assert.That(cardRandom.Remaining, Is.Zero);
        }

        [TestCase(ShopCardTier.Normal)]
        [TestCase(ShopCardTier.Strong)]
        public void WeightedCardSlotsRenormalizeWhenOnlyOneTierHasStock(ShopCardTier tier)
        {
            var available = new ShopCardProduct(new CardDefinition("fixture", 3), tier);
            var otherTier = tier == ShopCardTier.Normal ? ShopCardTier.Strong : ShopCardTier.Normal;
            var excluded = new ShopCardProduct(new CardDefinition("basic", 3), otherTier, isBasic: true);
            var cardRandom = new ScriptedCardRandom((1, 0), (1, 0), (1, 0));
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, new[] { available, excluded }, 80, 20)),
                cardRandom);

            Assert.That(shop.CardOffers.All(offer => offer.Product == available), Is.True);
            Assert.That(cardRandom.Remaining, Is.Zero);
        }

        [Test]
        public void OmittedTierWeightsPreserveTheFlatProductDraw()
        {
            var products = new[]
            {
                new ShopCardProduct(new CardDefinition("normal-a", 3), ShopCardTier.Normal),
                new ShopCardProduct(new CardDefinition("normal-b", 3), ShopCardTier.Normal),
                new ShopCardProduct(new CardDefinition("strong", 4), ShopCardTier.Strong)
            };
            var cardRandom = new ScriptedCardRandom((3, 2), (3, 1), (3, 0));
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, products)), cardRandom);

            Assert.That(shop.CardOffers.Select(offer => offer.Product.Card.Id),
                Is.EqualTo(new[] { "strong", "normal-b", "normal-a" }));
            Assert.That(cardRandom.Remaining, Is.Zero);
        }

        private static ShopSettings Settings(ShopCardSettings cards = null)
        {
            return new ShopSettings(6, 5, 1, 3, 1, 1,
                new[] { new ShopProduct(1, ShopTier.Low), new ShopProduct(2, ShopTier.Low) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 },
                new[] { new[] { 60, 30, 10 } }, cards);
        }

        private static ShopState Open(ShopSettings settings, Random cardRandom = null, bool chargeFatalPayments = false)
        {
            var dice = Enumerable.Repeat(new SixSidedDie(1, 2, 3, 4, 5, 6), 4).ToArray();
            return new ShopState(settings, 1, dice, new Random(19), cardRandom, chargeFatalPayments);
        }

        private static (int, int?)[] ModificationStock(ShopState shop) =>
            shop.Offers.Select(offer => (offer.Product.Id, offer.AssignedTargetIndex)).ToArray();

        private sealed class ScriptedCardRandom : Random
        {
            private readonly Queue<(int Maximum, int Value)> draws;

            public int Remaining => draws.Count;

            public ScriptedCardRandom(params (int Maximum, int Value)[] draws) =>
                this.draws = new Queue<(int Maximum, int Value)>(draws);

            public override int Next(int maxValue)
            {
                var draw = draws.Dequeue();
                Assert.That(maxValue, Is.EqualTo(draw.Maximum));
                return draw.Value;
            }
        }
    }
}
