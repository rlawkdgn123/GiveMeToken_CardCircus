using System;
using System.Linq;
using Game.Core.Dice;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class ShopTests
    {
        [Test]
        public void ShopQuotesFixedAndChoiceTargetsWithIndependentSurcharges()
        {
            var settings = Settings(new[] { new ShopProduct(50, ShopTier.Low) });
            var shop = new ShopState(settings, 6, Dice(), new Random(116));
            var options = shop.GetPurchaseOptions();

            Assert.That(settings.VisitCount, Is.EqualTo(18));
            Assert.That(shop.PhaseIndex, Is.Zero);
            Assert.That(settings.GetPhaseIndex(7), Is.EqualTo(1));
            Assert.That(settings.GetPhaseIndex(18), Is.EqualTo(2));
            Assert.That(shop.Offers.Count, Is.EqualTo(6));
            Assert.That(shop.Offers.Count(offer => offer.AssignedTargetIndex.HasValue), Is.EqualTo(5));
            Assert.That(options.Count, Is.EqualTo(54));
            Assert.That(options.All(option => option.FaceIndex.HasValue && option.ExpectedTotalChange == 1), Is.True);
            Assert.That(options.All(option => option.Offer.AssignedTargetIndex.HasValue
                ? option.TargetIndex == option.Offer.AssignedTargetIndex && option.Cost == 3
                : option.Cost == 4), Is.True);
            Assert.That(shop.MinimumPurchaseCost == 3, Is.True);
        }

        [Test]
        public void RejectedTransactionsConsumeNoRandomness()
        {
            var settings = Settings(new[] { new ShopProduct(54, ShopTier.Medium) });
            var random = new CountingZeroRandom();
            var shop = new ShopState(settings, 1, Dice(), random);
            int drawsBeforeQuotes = random.Draws;
            var quotes = shop.GetPurchaseOptions();
            var first = quotes[0];
            var willBecomeStale = quotes.First(option => option.TargetIndex == first.TargetIndex
                && !ReferenceEquals(option.Offer, first.Offer));

            Assert.That(random.Draws, Is.EqualTo(drawsBeforeQuotes));
            Assert.That(shop.TryPurchase(first, -1, out _), Is.False);
            Assert.That(shop.TryPurchase(first, first.Cost - 1, out _), Is.False);
            Assert.That(shop.TryReroll(shop.NextRerollCost - 1, out var remainder), Is.False);
            Assert.That(remainder == 2, Is.True);
            Assert.That(random.Draws, Is.EqualTo(drawsBeforeQuotes));
            Assert.That(first.Offer.IsSold, Is.False);

            var originalDice = shop.Dice;
            Assert.That(shop.TryPurchase(first, 10, out var result), Is.True);
            Assert.That(random.Draws, Is.EqualTo(drawsBeforeQuotes + 1));
            Assert.That(result.RemainingBalance == 10 - result.Cost, Is.True);
            Assert.That(result.TotalChange == 1 && originalDice[first.TargetIndex].Total == 21, Is.True);
            Assert.That(shop.Dice[first.TargetIndex].Total == 22, Is.True);
            Assert.That(shop.Offers.Count(offer => offer.IsSold), Is.EqualTo(1));

            Assert.That(shop.TryPurchase(willBecomeStale, 10, out _), Is.False);
            Assert.That(shop.TryPurchase(first, 10, out _), Is.False);
            Assert.That(random.Draws, Is.EqualTo(drawsBeforeQuotes + 1));
        }

        [Test]
        public void RerollReplacesEverySlotAndIncrementsOnlyThisShopsCost()
        {
            var settings = Settings(new[] { new ShopProduct(1, ShopTier.Low) });
            var random = new Random(19);
            var shop = new ShopState(settings, 1, Dice(), random);
            var originalOffers = shop.Offers;
            var oldQuote = shop.GetPurchaseOptions()[0];

            Assert.That(shop.TryReroll(10, out var remaining), Is.True);
            Assert.That(remaining == 7 && shop.NextRerollCost == 6, Is.True);
            Assert.That(originalOffers.All(offer => !offer.IsAvailable), Is.True);
            Assert.That(shop.Offers.Count, Is.EqualTo(6));
            Assert.That(shop.Offers.All(offer => offer.IsAvailable && !offer.IsSold), Is.True);
            Assert.That(shop.TryPurchase(oldQuote, 10, out _), Is.False);
            Assert.That(new ShopState(settings, 2, shop.Dice, random).NextRerollCost == 3, Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FatalModificationPaymentMatchesPreviewAndDoesNotApplyTheProduct(int shortfall)
        {
            var settings = Settings(new[] { new ShopProduct(54, ShopTier.Medium) });
            var random = new CountingZeroRandom();
            var shop = new ShopState(settings, 1, Dice(), random, chargeFatalPayments: true);
            var option = shop.GetPurchaseOptions()[0];
            var originalDice = shop.Dice;
            var balance = option.Cost - shortfall;
            int draws = random.Draws;

            var foreignShop = new ShopState(settings, 1, Dice(), new Random(30), chargeFatalPayments: true);
            var foreignOption = foreignShop.GetPurchaseOptions()[0];
            Assert.That(shop.PreviewPurchase(foreignOption, balance), Is.Null);
            Assert.That(shop.TryPurchase(foreignOption, balance, out _), Is.False);

            var preview = shop.PreviewPurchase(option, balance);
            Assert.That(preview.HasValue && preview.Value.WouldBeFatal, Is.True);
            Assert.That(preview.Value.HealthAfterPayment == -shortfall, Is.True);
            Assert.That(shop.TryPurchase(option, balance, out var receipt), Is.True);
            Assert.That(receipt.Completed, Is.False);
            Assert.That(receipt.RemainingBalance == preview.Value.HealthAfterPayment, Is.True);
            Assert.That(receipt.After, Is.SameAs(receipt.Before));
            Assert.That(receipt.TotalChange.IsZero, Is.True);
            Assert.That(shop.Dice, Is.SameAs(originalDice));
            Assert.That(option.Offer.IsAvailable && !option.Offer.IsSold, Is.True);
            Assert.That(shop.PreviewPurchase(option, receipt.RemainingBalance), Is.Null);
            Assert.That(shop.TryPurchase(option, receipt.RemainingBalance, out _), Is.False);
            Assert.That(random.Draws, Is.EqualTo(draws));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FatalRerollPaymentDoesNotConsumeRandomnessOrAdvancePrice(int shortfall)
        {
            var settings = Settings(new[] { new ShopProduct(1, ShopTier.Low) });
            var random = new CountingZeroRandom();
            var shop = new ShopState(settings, 1, Dice(), random, chargeFatalPayments: true);
            var originalOffers = shop.Offers;
            var originalCards = shop.CardOffers;
            var originalPrice = shop.NextRerollCost;
            var balance = originalPrice - shortfall;
            int draws = random.Draws;

            var preview = shop.PreviewReroll(balance);
            Assert.That(preview.HasValue && preview.Value.WouldBeFatal, Is.True);
            Assert.That(preview.Value.HealthAfterPayment == -shortfall, Is.True);
            Assert.That(shop.TryReroll(balance, out var remaining), Is.True);
            Assert.That(remaining == preview.Value.HealthAfterPayment, Is.True);
            Assert.That(shop.Offers, Is.SameAs(originalOffers));
            Assert.That(shop.CardOffers, Is.SameAs(originalCards));
            Assert.That(shop.NextRerollCost == originalPrice, Is.True);
            Assert.That(shop.PreviewReroll(remaining), Is.Null);
            Assert.That(random.Draws, Is.EqualTo(draws));
        }

        [Test]
        public void NegativeGrowthCanStillBePurchasedManually()
        {
            var settings = Settings(new[] { new ShopProduct(46, ShopTier.Low) });
            var shop = new ShopState(settings, 1, Dice(new SixSidedDie(2, 2, 2, 2, 2, 2)), new Random(27));
            var option = shop.GetPurchaseOptions()[0];

            Assert.That(option.ExpectedTotalChange == -6, Is.True);
            Assert.That(shop.TryPurchase(option, 10, out var result), Is.True);
            Assert.That(result.TotalChange == -6, Is.True);
        }

        [Test]
        public void EmptyRarityIsRenormalizedAndInvalidatedOfferStaysOnShelf()
        {
            var settings = Settings(new[] { new ShopProduct(9, ShopTier.Medium), new ShopProduct(57, ShopTier.Rare) },
                fixedSlots: 2, choiceSlots: 0, rarityWeights: new[] { 1, 1, 0 });
            var noEligibleRare = new ShopState(settings, 1, Dice(new SixSidedDie(3, 3, 3, 4, 4, 4)), new Random(22));
            Assert.That(noEligibleRare.Offers.All(offer => offer.Product.Id == 9), Is.True);

            // Both offers target the first die. The rare boost is drawn before the common low-face boost.
            var draws = new ScriptedRandom(0, 1, 0, 0, 0, 0, 0, 1);
            var shop = new ShopState(settings, 1, Dice(), draws);
            var rare = shop.Offers.First(offer => offer.Product.Id == 57);
            var common = shop.GetPurchaseOptions().First(option => option.Offer.Product.Id == 9);
            Assert.That(shop.TryPurchase(common, 10, out _), Is.True);
            Assert.That(shop.Offers, Does.Contain(rare));
            Assert.That(rare.IsAvailable, Is.False);
            Assert.That(rare.IsSold, Is.False);
            Assert.That(shop.GetPurchaseOptions(), Is.Empty);
        }

        private static SixSidedDie[] Dice(SixSidedDie die = null) =>
            Enumerable.Repeat(die ?? new SixSidedDie(1, 2, 3, 4, 5, 6), 4).ToArray();

        private static ShopSettings Settings(ShopProduct[] products, int fixedSlots = 5, int choiceSlots = 1,
            int[] rarityWeights = null)
        {
            return new ShopSettings(6, fixedSlots, choiceSlots, 3, 1, 1, products, new[] { 2, 4, 6, 8, 6 },
                rarityWeights ?? new[] { 92, 3, 5 },
                new[] { new[] { 60, 30, 10 }, new[] { 40, 40, 20 }, new[] { 25, 45, 30 } });
        }

        private sealed class CountingZeroRandom : Random
        {
            public int Draws { get; private set; }

            public override int Next(int maxValue)
            {
                Draws++;
                return 0;
            }

            public override int Next(int minValue, int maxValue)
            {
                Draws++;
                return minValue;
            }
        }

        private sealed class ScriptedRandom : Random
        {
            private readonly int[] draws;
            private int index;

            public ScriptedRandom(params int[] draws) => this.draws = draws;

            public override int Next(int maxValue)
            {
                Assert.That(index, Is.LessThan(draws.Length), "Unexpected additional random draw.");
                int value = draws[index++];
                Assert.That(value, Is.InRange(0, maxValue - 1));
                return value;
            }
        }
    }
}
