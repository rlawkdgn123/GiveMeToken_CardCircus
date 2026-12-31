using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Rules.Tests;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class CardShopTests
    {
        [Test]
        public void EachRowDoublesIndependentlyAndResetsOnShopEntry()
        {
            var settings = Settings(new ShopCardSettings(3, 6, 10, new[] { Product("fixture", ShopCardTier.Normal) }));
            var shop = Open(settings);
            foreach (int cost in new[] { 3, 6, 12, 24, 48 })
            {
                Assert.That(shop.NextCardRerollCost == cost && shop.NextRerollCost == cost, Is.True);
                Assert.That(shop.TryCardReroll(100, out var balance) && balance == 100 - cost, Is.True);
                Assert.That(shop.NextCardRerollCost == 2 * cost && shop.NextRerollCost == cost, Is.True);
                Assert.That(shop.TryReroll(100, out balance) && balance == 100 - cost, Is.True);
                Assert.That(shop.NextRerollCost == 2 * cost, Is.True);
            }
            var next = Open(settings);
            Assert.That(next.NextRerollCost == 3 && next.NextCardRerollCost == 3, Is.True);
        }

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
            var fixture = Product("fixture", tier);
            // 카탈로그에는 기본 카드(10000·10100)도 있지만 상점에는 나오지 않는다(T104).
            var settings = ShopCardSettings.FromCatalog(3, 6, 10, new[] { TestCards.C10000(), TestCards.C10100(), fixture.Card });
            Assert.That(settings.Products.Select(item => item.Card.Id), Is.EqualTo(new[] { "fixture" }));
            var shop = Open(Settings(settings));
            var offer = shop.CardOffers[0];
            var diceBefore = shop.Dice;

            Assert.That(shop.Offers.Count, Is.EqualTo(6));
            Assert.That(shop.CardOffers.Count, Is.EqualTo(3));
            Assert.That(shop.CardOffers.All(item => item.Card == fixture.Card && item.Cost == price && item.IsAvailable),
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
        public void RerollsReplaceOnlyTheirOwnRowAndChargeIndependentPrices()
        {
            var product = Product("fixture", ShopCardTier.Normal);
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
            Assert.That(shop.CardOffers, Is.SameAs(originalCards));
            Assert.That(shop.CardOffers[0].IsSold, Is.True);
            Assert.That(shop.NextCardRerollCost == 3, Is.True);
            var rerolledMods = shop.Offers;
            Assert.That(shop.TryCardReroll(balance, out var remaining), Is.True);
            Assert.That(remaining == 4 && shop.NextCardRerollCost == 6 && shop.NextRerollCost == 6, Is.True);
            Assert.That(shop.Offers, Is.SameAs(rerolledMods));
            Assert.That(shop.CardOffers, Is.Not.SameAs(originalCards));
            Assert.That(shop.Offers.Count + shop.CardOffers.Count, Is.EqualTo(9));
            Assert.That(shop.CardOffers.All(offer => offer.IsAvailable && !offer.IsSold), Is.True);
            Assert.That(shop.TryPurchase(oldModOption, 20, out _), Is.False);
            Assert.That(shop.TryPurchaseCard(originalCards[1], 20, out _), Is.False);
        }

        [Test]
        public void FatalCardRerollDoesNotConsumeOffersRandomnessOrAdvancePrice()
        {
            var product = Product("fixture", ShopCardTier.Normal);
            var random = new ScriptedCardRandom((1, 0), (1, 0), (1, 0), (1, 0));
            var shop = Open(Settings(new ShopCardSettings(4, 6, 10, new[] { product })), random, chargeFatalPayments: true);
            var cards = shop.CardOffers;
            var modifications = shop.Offers;
            Assert.That(shop.PreviewCardReroll(3).Value.WouldBeFatal, Is.True);
            Assert.That(shop.TryCardReroll(3, out var remaining), Is.True);
            Assert.That(remaining.IsZero, Is.True);
            Assert.That(shop.NextCardRerollCost == 3 && shop.NextRerollCost == 3, Is.True);
            Assert.That(shop.CardOffers, Is.SameAs(cards));
            Assert.That(shop.Offers, Is.SameAs(modifications));
            Assert.That(random.Remaining, Is.Zero);
            Assert.That(Open(Settings()).TryCardReroll(30, out _), Is.False);
        }

        [TestCase(0)]
        [TestCase(2)]
        public void FatalCardPaymentMatchesPreviewAndDoesNotAwardOrSellTheCard(int shortfall)
        {
            var product = Product("fixture", ShopCardTier.Normal);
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
                Product("normal-a", ShopCardTier.Normal),
                Product("normal-b", ShopCardTier.Normal),
                Product("normal-c", ShopCardTier.Normal),
                Product("strong", ShopCardTier.Strong)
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
            Assert.That(shop.TryCardReroll(20, out _), Is.True);
            Assert.That(shop.CardOffers.Select(offer => offer.Product.Card.Id),
                Is.EqualTo(new[] { "strong", "normal-b", "strong" }));
            Assert.That(ModificationStock(shop), Is.EqualTo(ModificationStock(modificationOnly)));
            Assert.That(cardRandom.Remaining, Is.Zero);
        }

        [TestCase(ShopCardTier.Normal)]
        [TestCase(ShopCardTier.Strong)]
        public void WeightedCardSlotsRenormalizeWhenOnlyOneTierHasStock(ShopCardTier tier)
        {
            var available = Product("fixture", tier);
            // 기본 카드는 카탈로그에 있어도 상점 표에서 빠지므로, 한 등급만 재고가 있으면 가중치를 그 등급으로 다시 정규화한다.
            var cardRandom = new ScriptedCardRandom((1, 0), (1, 0), (1, 0));
            var settings = ShopCardSettings.FromCatalog(3, 6, 10,
                new[] { TestCards.C10000(), TestCards.C10100(), available.Card }, 80, 20);
            var shop = Open(Settings(settings), cardRandom);
            Assert.That(shop.CardOffers.All(offer => offer.Card == available.Card), Is.True);
            Assert.That(cardRandom.Remaining, Is.Zero);
        }

        [Test]
        public void OmittedTierWeightsPreserveTheFlatProductDraw()
        {
            var products = new[]
            {
                Product("normal-a", ShopCardTier.Normal),
                Product("normal-b", ShopCardTier.Normal),
                Product("strong", ShopCardTier.Strong)
            };
            var cardRandom = new ScriptedCardRandom((3, 2), (3, 1), (3, 0));
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, products)), cardRandom);

            Assert.That(shop.CardOffers.Select(offer => offer.Product.Card.Id),
                Is.EqualTo(new[] { "strong", "normal-b", "normal-a" }));
            Assert.That(cardRandom.Remaining, Is.Zero);
        }


        [Test]
        public void BasicCardsCannotBeShopProductsAndTheTierComesFromTheCard()
        {
            Assert.Throws<ArgumentException>(() => new ShopCardProduct(TestCards.C10000()));
            Assert.Throws<ArgumentException>(() => new ShopCardProduct(TestCards.C10100()));
            Assert.That(Product("a", ShopCardTier.Normal).Tier, Is.EqualTo(ShopCardTier.Normal));
            Assert.That(Product("b", ShopCardTier.Strong).Tier, Is.EqualTo(ShopCardTier.Strong));
            Assert.Throws<ArgumentException>(() =>
                new ShopCardProduct(ShopCard("a", ShopCardTier.Normal), ShopCardTier.Strong), "the written tier must match the card");
        }

        [Test]
        public void CardPricesMustStayWithinTheirTier()
        {
            var normal = ShopCard("normal", ShopCardTier.Normal);
            var strong = ShopCard("strong", ShopCardTier.Strong);
            Assert.DoesNotThrow(() => new ShopCardSettings(3, 6, 10, new[] { new ShopCardProduct(normal), new ShopCardProduct(strong) }));
            Assert.Throws<ArgumentException>(() => new ShopCardSettings(3, 7, 10, new[] { new ShopCardProduct(normal) }));
            Assert.Throws<ArgumentException>(() => new ShopCardSettings(3, 6, 12, new[] { new ShopCardProduct(strong) }));
            Assert.Throws<ArgumentException>(() => new ShopCardSettings(3, 5, 6, new[] { new ShopCardProduct(normal) }));
        }

        [Test]
        public void HigherPricedNormalCardUsesItsListedPriceForPreviewAndPayment()
        {
            var card = new CardDefinition("premium", CardTier.Normal, 3, 8, true, new[] { TestCards.A(1) });
            var shop = Open(Settings(ShopCardSettings.FromCatalog(3, 6, 10, new[] { card })));
            var offer = shop.CardOffers[0];
            Assert.That(offer.Tier, Is.EqualTo(ShopCardTier.Normal));
            Assert.That(offer.Cost, Is.EqualTo(8));
            Assert.That(shop.PreviewCardPurchase(offer, 9).Value.HealthAfterPayment == 1, Is.True);
            Assert.That(shop.TryPurchaseCard(offer, 7, out _), Is.False);
            Assert.That(shop.TryPurchaseCard(offer, 9, out var receipt), Is.True);
            Assert.That(receipt.RemainingBalance == 1, Is.True);
            Assert.That(receipt.Card.Cost, Is.EqualTo(3));
        }

        [Test]
        public void ShopOffersExposeTheirCardAndTier()
        {
            var shop = Open(Settings(new ShopCardSettings(3, 6, 10, new[] { Product("only", ShopCardTier.Strong) })));
            var offer = shop.CardOffers[0];
            Assert.That(offer.Card.Id, Is.EqualTo("only"));
            Assert.That(offer.Tier, Is.EqualTo(ShopCardTier.Strong));
            Assert.That(offer.Cost, Is.EqualTo(10));
            Assert.That(offer.Card.Tier, Is.EqualTo(CardTier.Strong));
            Assert.That(offer.Card.Price, Is.EqualTo(10));
            Assert.That(offer.Card.Removable, Is.True);
        }

        // 등급·비용·가격은 CARD_SET_1 3절: 강한 4·10, 일반 3·6.
        private static CardDefinition ShopCard(string id, ShopCardTier tier) => tier == ShopCardTier.Strong
            ? new CardDefinition(id, CardTier.Strong, 4, 10, true, new[] { TestCards.A(1) })
            : new CardDefinition(id, CardTier.Normal, 3, 6, true, new[] { TestCards.A(1) });

        private static ShopCardProduct Product(string id, ShopCardTier tier) => new ShopCardProduct(ShopCard(id, tier));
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
