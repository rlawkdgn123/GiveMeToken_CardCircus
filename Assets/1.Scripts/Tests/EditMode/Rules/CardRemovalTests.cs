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
    /// <summary>상점 카드 제거(T76, 임시): 고정 칸, 방문당 1회, 가격 4 + 2 × 누적 제거 수, 덱 최소 4장, T56 치명 결제.</summary>
    public sealed class CardRemovalTests
    {
        [Test]
        public void DefaultShopDataCarriesTheT76Constants()
        {
            var removal = SimulationDataLoader.LoadDefault().Settings.Shop.CardRemoval;
            Assert.That(removal, Is.Not.Null);
            Assert.That(removal.BasePrice, Is.EqualTo(4));
            Assert.That(removal.PriceStep, Is.EqualTo(2));
            Assert.That(removal.MinimumDeckSize, Is.EqualTo(4));
            Assert.That(removal.MinimumDeckSize, Is.GreaterThanOrEqualTo(CombatDataLoader.LoadDefault().BattleSetup.OpeningHandCount));
        }

        [Test]
        public void RemovalIsOncePerVisitPricedByRunTotalAndBlockedAtTheMinimumDeck()
        {
            var balance = CombatDataLoader.LoadDefault();
            var shopSettings = SimulationDataLoader.LoadDefault().Settings.Shop;
            var run = new RunState(balance, StartingDice());

            // 1전: 체력 30 - 3 + 보상 1 = 28. 시작 덱 4장 = 최소라 제거 불가.
            WinBattle(run);
            run.OpenShop(shopSettings, 1, new Random(19), new ZeroRandom());
            Assert.That(run.Health, Is.EqualTo(new BigInteger(28)));
            Assert.That(run.CardRemovalQuote.Value.Block, Is.EqualTo(CardRemovalBlock.DeckAtMinimum));
            Assert.That(run.CardRemovalQuote.Value.Price, Is.EqualTo(new BigInteger(4)));
            Assert.That(run.PreviewCardRemoval(), Is.Null);
            Assert.That(run.TryRemoveCard(0, out _), Is.False);

            // 카드 1장(N1, 6)을 사 덱 5장 → 제거 가능, 가격 4. 기본 카드도 제거할 수 있다.
            Assert.That(run.TryPurchaseCard(run.CardOffers[0], out var bought), Is.True);
            Assert.That(bought.Cost, Is.EqualTo(6));
            Assert.That(run.CardRemovalQuote.Value.IsAvailable, Is.True);
            var preview = run.PreviewCardRemoval().Value;
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(22 - 4)));
            Assert.That(run.TryRemoveCard(0, out var removal), Is.True);
            Assert.That(removal.Completed, Is.True);
            Assert.That(removal.RemovedCard, Is.SameAs(balance.BaseCard));
            Assert.That(removal.Cost, Is.EqualTo(new BigInteger(4)));
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(removal.RemainingBalance, Is.EqualTo(run.Health));
            Assert.That(run.Deck.Count, Is.EqualTo(4));
            Assert.That(run.Deck.Count(card => ReferenceEquals(card, balance.BaseCard)), Is.EqualTo(3));
            Assert.That(run.CardRemovals, Is.EqualTo(1));

            // 같은 방문 두 번째는 불가(가격은 다음 6으로 표시). 리롤해도 되살아나지 않는다.
            Assert.That(run.CardRemovalQuote.Value.Block, Is.EqualTo(CardRemovalBlock.UsedThisVisit));
            Assert.That(run.CardRemovalQuote.Value.Price, Is.EqualTo(new BigInteger(6)));
            Assert.That(run.TryRemoveCard(0, out _), Is.False);
            Assert.That(run.TryReroll(out _), Is.True);
            Assert.That(run.CardRemovalQuote.Value.Block, Is.EqualTo(CardRemovalBlock.UsedThisVisit));

            // 2전(덱 4장으로 전투 가능): 체력 15 - 3 + 1 = 13. 다음 방문 가격은 누적으로 6.
            WinBattle(run);
            run.OpenShop(shopSettings, 2, new Random(29), new ZeroRandom());
            Assert.That(run.Health, Is.EqualTo(new BigInteger(13)));
            Assert.That(run.CardRemovalQuote.Value.Block, Is.EqualTo(CardRemovalBlock.DeckAtMinimum));
            Assert.That(run.TryPurchaseCard(run.CardOffers[0], out var secondBuy), Is.True);
            var boughtCard = secondBuy.Card;
            Assert.That(run.CardRemovalQuote.Value.Price, Is.EqualTo(new BigInteger(6)));
            Assert.That(run.TryRemoveCard(run.Deck.Count - 1, out var second), Is.True);
            Assert.That(second.RemovedCard, Is.SameAs(boughtCard));
            Assert.That(second.Cost, Is.EqualTo(new BigInteger(6)));
            Assert.That(run.Health, Is.EqualTo(new BigInteger(13 - 6 - 6)));
            Assert.That(run.CardRemovals, Is.EqualTo(2));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FatalRemovalChargesHealthWithoutRemovingTheCard(int excess)
        {
            var run = new RunState(CombatDataLoader.LoadDefault(), StartingDice());
            WinBattle(run);
            BigInteger health = run.Health;
            // 카드 값 1로 덱을 5장으로 만든 뒤, 제거 가격 = 남은 체력 + excess.
            run.OpenShop(FixtureShop(cardPrice: 1, removal: new CardRemovalSettings((int)health - 1 + excess, 2, 4)), 1,
                new Random(19), new ZeroRandom());
            Assert.That(run.TryPurchaseCard(run.CardOffers[0], out _), Is.True);
            var deck = run.Deck.ToArray();
            var preview = run.PreviewCardRemoval().Value;
            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(-excess)));

            Assert.That(run.TryRemoveCard(0, out var result), Is.True);
            Assert.That(result.Completed, Is.False);
            Assert.That(result.RemovedCard, Is.Null);
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.Deck, Is.EqualTo(deck));
            Assert.That(run.CardRemovals, Is.Zero);
            Assert.That(run.TryRemoveCard(0, out _), Is.False);
        }

        [Test]
        public void ShopQuotesRemovalFromSettingsAndReportsWhenItIsNotOffered()
        {
            var dice = StartingDice();
            var withRemoval = new ShopState(FixtureShop(6, removal: new CardRemovalSettings(4, 2, 4)), 1, dice, new Random(3));
            Assert.That(withRemoval.QuoteCardRemoval(3, 10).Price, Is.EqualTo(new BigInteger(4 + 2 * 3)));
            Assert.That(withRemoval.QuoteCardRemoval(0, 4).Block, Is.EqualTo(CardRemovalBlock.DeckAtMinimum));
            Assert.That(withRemoval.QuoteCardRemoval(0, 5).IsAvailable, Is.True);

            var without = new ShopState(FixtureShop(6), 1, dice, new Random(3));
            var quote = without.QuoteCardRemoval(0, 10);
            Assert.That(quote.Block, Is.EqualTo(CardRemovalBlock.NotOffered));
            Assert.That(quote.Price, Is.Null);
            Assert.That(without.PreviewCardRemoval(0, 10, 30), Is.Null);
            Assert.That(without.TryPayCardRemoval(0, 10, 30, out _), Is.False);
        }

        private static void WinBattle(RunState run)
        {
            var battle = run.StartBattle(Enemy(1), new Random(23), 10);
            battle.PlayCard(0);
            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Won));
        }

        private static EnemyDefinition Enemy(int manpower) =>
            new EnemyDefinition("removal-test-enemy", 1, EnemyTier.Easy, manpower, 20, 1, new[] { 1, 1, 1, 1, 1, 1 });

        private static SixSidedDie[] StartingDice() =>
            new[] { 1, 3, 2, 5 }.Select(face => new SixSidedDie(Enumerable.Repeat(face, SixSidedDie.FaceCount))).ToArray();

        private static ShopSettings FixtureShop(int cardPrice, CardRemovalSettings removal = null)
        {
            var card = new CardDefinition("shop-fixture", 3, new[] { new CardStep(1, hit: CardHit.Full) });
            var cards = new ShopCardSettings(3, cardPrice, cardPrice, new[] { new ShopCardProduct(card, ShopCardTier.Normal) });
            return new ShopSettings(6, 5, 1, 3, 0, 0, new[] { new ShopProduct(1, ShopTier.Low) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, cards, removal);
        }

        private sealed class ZeroRandom : Random
        {
            public override int Next(int maxValue) => 0;
        }
    }
}
