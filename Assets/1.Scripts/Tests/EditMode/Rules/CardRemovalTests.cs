using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 상점 카드 제거(T76·T104, 임시)의 코어 규칙: 고정 칸 가격 4 + 2 × 누적 제거 수, 방문당 1회, 덱 최소 4장, 제거 불가(Removable false) 카드,
    /// 제거할 수 있는 카드가 없으면 칸 비활성. 덱을 가진 RunState의 제거 흐름(TryRemoveCard)은 App 쪽 테스트가 다룬다.
    /// </summary>
    public sealed class CardRemovalTests
    {
        [Test]
        public void PriceIsTheBasePlusTheStepTimesTheRemovalsDoneThisRun()
        {
            var settings = new CardRemovalSettings(4, 2, 4);
            Assert.That(Enumerable.Range(0, 4).Select(settings.PriceAfter), Is.EqualTo(new BigInteger[] { 4, 6, 8, 10 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => settings.PriceAfter(-1));
        }

        [Test]
        public void BasicCardsAreNotRemovableAndShopCardsAre()
        {
            Assert.That(TestCards.C10000().Removable, Is.False);
            Assert.That(TestCards.C10100().Removable, Is.False);
            Assert.That(CardRemoval.IsRemovable(TestCards.C10000()), Is.False);
            Assert.That(CardRemoval.IsRemovable(TestCards.C10100()), Is.False);
            Assert.That(CardRemoval.IsRemovable(TestCards.Normal("20000", TestCards.A(1))), Is.True);
            Assert.That(CardRemoval.IsRemovable(null), Is.False);
        }

        [Test]
        public void HasRemovableIsTrueOnlyWhenTheDeckHoldsAtLeastOneRemovableCard()
        {
            var basics = new[] { TestCards.C10000(), TestCards.C10000(), TestCards.C10000(), TestCards.C10100() };
            Assert.That(CardRemoval.HasRemovable(basics), Is.False, "the starting deck has nothing to remove");
            Assert.That(CardRemoval.HasRemovable(basics.Concat(new[] { TestCards.Normal("20000", TestCards.A(1)) })), Is.True);
            Assert.That(CardRemoval.HasRemovable(Array.Empty<CardDefinition>()), Is.False);
            Assert.Throws<ArgumentNullException>(() => CardRemoval.HasRemovable(null));
        }

        [Test]
        public void ShopQuotesRemovalFromSettingsAndReportsWhenItIsNotOffered()
        {
            var dice = StartingDice();
            var withRemoval = new ShopState(FixtureShop(removal: new CardRemovalSettings(4, 2, 4)), 1, dice, new Random(3));
            Assert.That(withRemoval.QuoteCardRemoval(3, 10).Price, Is.EqualTo(new BigInteger(4 + 2 * 3)));
            Assert.That(withRemoval.QuoteCardRemoval(0, 4).Block, Is.EqualTo(CardRemovalBlock.DeckAtMinimum));
            Assert.That(withRemoval.QuoteCardRemoval(0, 5).IsAvailable, Is.True);

            var without = new ShopState(FixtureShop(), 1, dice, new Random(3));
            var quote = without.QuoteCardRemoval(0, 10);
            Assert.That(quote.Block, Is.EqualTo(CardRemovalBlock.NotOffered));
            Assert.That(quote.Price, Is.Null);
            Assert.That(without.PreviewCardRemoval(0, 10, 30), Is.Null);
            Assert.That(without.TryPayCardRemoval(0, 10, 30, out _), Is.False);
        }

        [Test]
        public void TheDeckAddsTheNoRemovableCardBlockToAnOtherwiseAvailableQuote()
        {
            var shop = new ShopState(FixtureShop(removal: new CardRemovalSettings(4, 2, 4)), 1, StartingDice(), new Random(3));
            var basicsOnly = new[] { TestCards.C10000(), TestCards.C10000(), TestCards.C10000(), TestCards.C10100(), TestCards.C10000() };
            var withShopCard = basicsOnly.Concat(new[] { TestCards.Normal("20000", TestCards.A(1)) }).ToArray();

            // 덱이 5장이라 장수로는 막히지 않지만 제거할 수 있는 카드가 없다.
            var plain = shop.QuoteCardRemoval(0, basicsOnly.Length);
            Assert.That(plain.IsAvailable, Is.True);
            var blocked = CardRemoval.WithDeck(plain, basicsOnly);
            Assert.That(blocked.Block, Is.EqualTo(CardRemovalBlock.NoRemovableCard));
            Assert.That(blocked.IsAvailable, Is.False);
            Assert.That(blocked.Price, Is.EqualTo(new BigInteger(4)), "the price is still shown");

            Assert.That(CardRemoval.WithDeck(plain, withShopCard).IsAvailable, Is.True);

            // 이미 다른 이유로 막혀 있으면 그 이유를 그대로 둔다(우선순위: 칸 없음 > 방문당 1회 > 최소 장수 > 제거 가능 카드 없음).
            var atMinimum = shop.QuoteCardRemoval(0, 4);
            Assert.That(CardRemoval.WithDeck(atMinimum, basicsOnly.Take(4)).Block, Is.EqualTo(CardRemovalBlock.DeckAtMinimum));
        }


        [Test]
        public void ChoosingANonRemovableOrOutOfRangeDeckCardIsRejected()
        {
            var deck = new[] { TestCards.C10000(), TestCards.Normal("20000", TestCards.A(1)), TestCards.C10100() };
            Assert.That(CardRemoval.CanRemoveAt(deck, 0), Is.False, "10000 is a basic card");
            Assert.That(CardRemoval.CanRemoveAt(deck, 1), Is.True);
            Assert.That(CardRemoval.CanRemoveAt(deck, 2), Is.False, "10100 is a basic card");
            Assert.That(CardRemoval.CanRemoveAt(deck, -1), Is.False);
            Assert.That(CardRemoval.CanRemoveAt(deck, 3), Is.False);
            Assert.Throws<ArgumentNullException>(() => CardRemoval.CanRemoveAt(null, 0));
        }
        [Test]
        public void OncePaidTheVisitIsUsedAndRerollsDoNotRestoreIt()
        {
            var shop = new ShopState(FixtureShop(removal: new CardRemovalSettings(4, 2, 4)), 1, StartingDice(), new Random(3));
            Assert.That(shop.TryPayCardRemoval(0, 5, 30, out var payment), Is.True);
            Assert.That(payment.HealthAfterPayment, Is.EqualTo(new BigInteger(26)));
            Assert.That(shop.CardRemovalUsed, Is.True);
            Assert.That(shop.QuoteCardRemoval(1, 5).Block, Is.EqualTo(CardRemovalBlock.UsedThisVisit));
            Assert.That(shop.QuoteCardRemoval(1, 5).Price, Is.EqualTo(new BigInteger(6)), "the next price is shown");
            Assert.That(shop.TryPayCardRemoval(1, 5, 26, out _), Is.False);
            Assert.That(shop.TryReroll(20, out _), Is.True);
            Assert.That(shop.QuoteCardRemoval(1, 5).Block, Is.EqualTo(CardRemovalBlock.UsedThisVisit));
        }

        private static SixSidedDie[] StartingDice() =>
            new[] { 1, 3, 2, 5 }.Select(face => new SixSidedDie(Enumerable.Repeat(face, SixSidedDie.FaceCount))).ToArray();

        private static ShopSettings FixtureShop(CardRemovalSettings removal = null)
        {
            var card = new CardDefinition("shop-fixture", CardTier.Normal, 3, 6, true, new[] { TestCards.A(1) });
            var cards = new ShopCardSettings(3, 6, 10, new[] { new ShopCardProduct(card) });
            return new ShopSettings(6, 5, 1, 3, 0, 0, new[] { new ShopProduct(1, ShopTier.Low) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, cards, removal);
        }
    }
}
