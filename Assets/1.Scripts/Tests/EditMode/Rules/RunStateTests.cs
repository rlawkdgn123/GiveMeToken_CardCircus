using System;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    public sealed class RunStateTests
    {
        // C-012(a): 상점에서 산 카드는 덱 끝(인스턴스 5)에 붙는다. 전투 시작 섞기 뒤 고정 시드에서 첫 손패에 들어오는 사례와 안 들어오는 사례.
        // 시드별 첫 손패(인스턴스 번호, 덱 6장 = 기본 0~4 + 산 카드 5): Random(5) → [5,0,3,4], Random(0) → [2,0,1,3] (T105-D 시작 섞기·시작 덱 하한 5 기준 재현값).
        [TestCase(5, true, new[] { 5, 0, 3, 4 })]
        [TestCase(0, false, new[] { 2, 0, 1, 3 })]
        public void ABoughtCardAtTheEndOfTheDeckCanBeInTheFirstHandAtAFixedSeed(int seed, bool inFirstHand, int[] firstHand)
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            run.OpenShop(FixtureShop(6, 3), 1, new Random(19), new ZeroRandom());
            Assert.That(run.TryPurchaseCard(run.CardOffers[0], out var receipt), Is.True);
            Assert.That(run.Deck.Last(), Is.SameAs(receipt.Card), "the bought card is appended at the end of the run deck");

            var battle = run.StartBattle(Enemy(100), new Random(seed), 10);

            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(firstHand));
            Assert.That(battle.Hand.Any(card => ReferenceEquals(card.Definition, receipt.Card)), Is.EqualTo(inFirstHand));
            Assert.That(battle.Hand.Concat(battle.DrawPileCards).Count(card => card.InstanceId == run.Deck.Count - 1), Is.EqualTo(1),
                "either way the bought card is in the battle exactly once");
        }

        // C-012(b): 런으로 전투를 시작해 섞은 뒤(그리고 몇 번 낸 뒤)에도 RunState의 런 덱 원본 순서·내용은 그대로다. 섞는 것은 전투용 사본뿐이다.
        [Test]
        public void StartingABattleThroughTheRunShufflesOnlyTheBattleCopyAndLeavesTheRunDeckOrderAlone()
        {
            var shop = FixtureShop(6, 3);
            for (int seed = 0; seed < 40; seed++)
            {
                var run = new RunState(Balance(), StartingDice());
                WinBattle(run);
                run.OpenShop(shop, 1, new Random(19), new ZeroRandom());
                Assert.That(run.TryPurchaseCard(run.CardOffers[0], out _), Is.True);
                var deckBefore = run.Deck.ToArray();

                var battle = run.StartBattle(Enemy(100), new Random(seed), 10);
                battle.PlayCard(0);
                battle.Pass();

                Assert.That(run.Deck, Is.EqualTo(deckBefore), $"seed {seed}: the run deck keeps its original order");
                Assert.That(battle.Hand.Concat(battle.DiscardPile).Concat(battle.DrawPileCards).Count(), Is.EqualTo(deckBefore.Length),
                    $"seed {seed}: the battle holds every deck card once");
            }
        }

        [Test]
        public void BuyingRepeatedOffersSpendsHealthAndAddsDistinctPlayableCopiesToTheNextBattle()
        {
            var balance = Balance();
            var shop = FixtureShop(6, 3);
            var run = new RunState(balance, StartingDice());
            WinBattle(run);
            run.OpenShop(shop, 1, new Random(19), new ZeroRandom());

            int initialDeckCount = run.Deck.Count;
            var first = run.CardOffers[0];
            var second = run.CardOffers[1];
            var unusedOffer = run.CardOffers[2];
            Assert.That(first.Product.Card.Id, Is.EqualTo("10001"));
            Assert.That(second.Product.Card, Is.SameAs(first.Product.Card));
            BigInteger healthBeforePurchase = run.Health;
            var preview = run.PreviewCardPurchase(first).Value;
            Assert.That(preview.WouldBeFatal, Is.False);
            Assert.That(run.Health, Is.EqualTo(healthBeforePurchase));

            Assert.That(run.TryPurchaseCard(first, out var firstReceipt), Is.True);
            Assert.That(firstReceipt.Card, Is.SameAs(first.Product.Card));
            Assert.That(firstReceipt.Cost, Is.EqualTo(6));
            Assert.That(run.Health, Is.EqualTo(healthBeforePurchase - firstReceipt.Cost));
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.PreviewCardPurchase(first), Is.Null);
            Assert.That(run.TryPurchaseCard(first, out _), Is.False);
            Assert.That(run.Health, Is.EqualTo(firstReceipt.RemainingBalance));
            Assert.That(run.Deck.Count, Is.EqualTo(initialDeckCount + 1));

            Assert.That(run.TryPurchaseCard(second, out var secondReceipt), Is.True);
            Assert.That(secondReceipt.Card, Is.SameAs(firstReceipt.Card));
            Assert.That(run.Deck.Skip(initialDeckCount), Is.EqualTo(new[] { firstReceipt.Card, secondReceipt.Card }));
            var nextBattle = run.StartBattle(Enemy(100), new Random(23), 10);

            Assert.That(nextBattle.PlayerHealth, Is.EqualTo(healthBeforePurchase - firstReceipt.Cost - secondReceipt.Cost));
            Assert.That(run.TryPurchaseCard(unusedOffer, out _), Is.False);
            // T122: 전투 시작 때 덱 6장(기본 4 + 산 복사본 2)이 섞이므로 시작 손패 4장에 복사본이 있을 수도, 없을 수도 있다.
            // 복사본의 인스턴스 번호는 덱에서의 원래 자리(4, 5)라 섞여도 그대로다. 손패와 드로우 더미를 합쳐 두 복사본이 다른 인스턴스로 들어 있는지 본다.
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드 Random(23)의 결과가 바뀐다. 이전 시작 손패는 늘 기본 카드 4장(덱 순서) → 지금은 섞인 6장 중 4장,
            // 이전 산 복사본의 손패 위치는 마지막 칸 → 지금은 섞기에 따라 다르다(시드 Random(23)로 재현 가능).
            var pool = nextBattle.Hand.Concat(nextBattle.DrawPileCards).ToList();
            Assert.That(pool.Count, Is.EqualTo(initialDeckCount + 2));
            var firstCopy = pool.Single(card => card.InstanceId == initialDeckCount);
            var secondCopy = pool.Single(card => card.InstanceId == initialDeckCount + 1);
            Assert.That(firstCopy.Definition, Is.SameAs(firstReceipt.Card));
            Assert.That(secondCopy.Definition, Is.SameAs(secondReceipt.Card));
            Assert.That(secondCopy.InstanceId, Is.Not.EqualTo(firstCopy.InstanceId));

            // 첫 복사본이 손패에 올 때까지 손패 0번을 낸다(카드를 낼 때마다 손패가 통째로 바뀐다), 오면 그 카드를 낸다.
            for (int guard = 0; guard < 6 && !nextBattle.Hand.Contains(firstCopy); guard++)
                nextBattle.PlayCard(0);
            Assert.That(nextBattle.Hand, Does.Contain(firstCopy), "the bought copy is playable in some hand");
            int copyIndex = nextBattle.Hand.ToList().IndexOf(firstCopy);
            Assert.That(nextBattle.PreviewCard(copyIndex).HasSupportedEffect, Is.True);
            var attack = nextBattle.PlayCard(copyIndex);

            Assert.That(attack.Card, Is.SameAs(firstCopy));
            Assert.That(attack.CardDamage, Is.EqualTo(new BigInteger(7)), "10001: 눈 1 + 6");
            Assert.That(attack.PaidCost, Is.EqualTo(3));
            Assert.That(run.Health, Is.EqualTo(nextBattle.PlayerHealth));
        }

        [Test]
        public void CardRerollOnlySpendsItsFeeAndStaleOfferCannotAlterDeckOrHealth()
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            var shop = FixtureShop(6, 3);
            run.OpenShop(shop, 1, new Random(19), new ZeroRandom());
            var staleOffer = run.CardOffers[0];
            var deck = run.Deck.ToArray();
            BigInteger health = run.Health;

            Assert.That(run.TryCardReroll(out var remainingHealth), Is.True);
            Assert.That(remainingHealth, Is.EqualTo(health - shop.RerollPriceStep));
            Assert.That(run.Health, Is.EqualTo(remainingHealth));
            Assert.That(run.CardOffers[0], Is.Not.SameAs(staleOffer));
            Assert.That(run.PreviewCardPurchase(staleOffer), Is.Null);
            Assert.That(run.TryPurchaseCard(staleOffer, out _), Is.False);
            Assert.That(run.Deck, Is.EqualTo(deck));
            Assert.That(run.Health, Is.EqualTo(remainingHealth));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FatalCardPurchaseChargesHealthWithoutAddingCard(int excess)
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            BigInteger health = run.Health;
            run.OpenShop(FixtureShop((int)health + excess, 3), 1, new Random(19), new ZeroRandom());
            var offer = run.CardOffers[0];
            var deck = run.Deck.ToArray();
            var preview = run.PreviewCardPurchase(offer).Value;
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(-excess)));
            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(run.Health, Is.EqualTo(health));

            Assert.That(run.TryPurchaseCard(offer, out var receipt), Is.True);
            Assert.That(receipt.Completed, Is.False);
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(receipt.RemainingBalance, Is.EqualTo(run.Health));
            Assert.That(run.Deck, Is.EqualTo(deck));
            Assert.That(offer.IsSold, Is.False);
            Assert.That(run.PreviewCardPurchase(offer), Is.Null);
            Assert.That(run.TryPurchaseCard(offer, out _), Is.False);
            Assert.Throws<InvalidOperationException>(() => run.StartBattle(Enemy(1), new Random(23), 10));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FatalRerollChargesHealthWithoutReplacingOffers(int excess)
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            BigInteger health = run.Health;
            run.OpenShop(FixtureShop(6, (int)health + excess), 1, new Random(19), new ZeroRandom());
            var cards = run.CardOffers;
            var modifications = run.ModificationOffers;
            var preview = run.PreviewReroll().Value;
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(-excess)));
            Assert.That(preview.WouldBeFatal, Is.True);

            Assert.That(run.TryReroll(out var remainingHealth), Is.True);
            Assert.That(remainingHealth, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.Health, Is.EqualTo(remainingHealth));
            Assert.That(run.CardOffers, Is.SameAs(cards));
            Assert.That(run.ModificationOffers, Is.SameAs(modifications));
            Assert.That(run.NextRerollCost, Is.EqualTo(health + excess));
            Assert.That(run.PreviewReroll(), Is.Null);
            Assert.That(run.TryReroll(out _), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FatalModificationChargesHealthWithoutChangingDice(int excess)
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            BigInteger health = run.Health;
            run.OpenShop(FixtureShop(6, 3, (int)health + excess), 1, new Random(19), new ZeroRandom());
            var option = run.GetModificationOptions().First();
            var dice = run.Dice;
            var preview = run.PreviewModificationPurchase(option).Value;
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(-excess)));
            Assert.That(preview.WouldBeFatal, Is.True);

            Assert.That(run.TryPurchaseModification(option, out var receipt), Is.True);
            Assert.That(receipt.Completed, Is.False);
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(receipt.RemainingBalance, Is.EqualTo(run.Health));
            Assert.That(run.Dice, Is.SameAs(dice));
            Assert.That(option.Offer.IsSold, Is.False);
            Assert.That(run.PreviewModificationPurchase(option), Is.Null);
            Assert.That(run.TryPurchaseModification(option, out _), Is.False);
        }

        [Test]
        public void ShopOpensOnlyAfterNonBossVictoryAndMustOpenBeforeTheNextBattle()
        {
            var run = new RunState(Balance(), StartingDice());
            var shop = FixtureShop(6, 3);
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

        // T104: 제거 불가(Removable false) 카드는 못 고르고, 제거할 수 있는 카드가 하나도 없으면 제거 칸이 NoRemovableCard로 막힌다.
        [Test]
        public void RemovalRejectsUnremovableCardsAndBlocksTheSlotWhenNothingIsRemovable()
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            run.OpenShop(FixtureShop(6, 3, removal: new CardRemovalSettings(4, 2, 1)), 1, new Random(19), new ZeroRandom());
            var deck = run.Deck.ToArray();
            BigInteger health = run.Health;

            var quote = run.CardRemovalQuote.Value;
            Assert.That(quote.IsAvailable, Is.False);
            Assert.That(quote.Block, Is.EqualTo(CardRemovalBlock.NoRemovableCard));
            Assert.That(quote.Price, Is.EqualTo(new BigInteger(4)));
            Assert.That(run.PreviewCardRemoval(), Is.Null);
            Assert.That(run.TryRemoveCard(0, out var result), Is.False);
            Assert.That(result, Is.Null);
            Assert.That(run.Deck, Is.EqualTo(deck));
            Assert.That(run.Health, Is.EqualTo(health));
            Assert.That(run.CardRemovals, Is.Zero);
        }

        [Test]
        public void RemovalPicksOnlyRemovableCardsAndChargesThePriceOnce()
        {
            var run = new RunState(Balance(), StartingDice());
            WinBattle(run);
            run.OpenShop(FixtureShop(6, 3, removal: new CardRemovalSettings(4, 2, 1)), 1, new Random(19), new ZeroRandom());
            Assert.That(run.TryPurchaseCard(run.CardOffers[0], out _), Is.True);
            Assert.That(run.Deck.Select(card => card.Id), Is.EqualTo(new[] { "10000", "10000", "10000", "10000", "10000", "10001" }));
            BigInteger health = run.Health;

            Assert.That(run.CardRemovalQuote.Value.IsAvailable, Is.True, "제거할 수 있는 카드가 생기면 열린다");
            Assert.That(run.PreviewCardRemoval().Value.HealthAfterPayment, Is.EqualTo(health - 4));
            Assert.That(run.TryRemoveCard(0, out var basic), Is.False, "기본 카드는 고를 수 없다");
            Assert.That(basic, Is.Null);
            Assert.That(run.Health, Is.EqualTo(health));
            Assert.That(run.CardRemovals, Is.Zero);

            Assert.That(run.TryRemoveCard(5, out var removal), Is.True);
            Assert.That(removal.Completed, Is.True);
            Assert.That(removal.RemovedCard.Id, Is.EqualTo("10001"));
            Assert.That(removal.Cost, Is.EqualTo(new BigInteger(4)));
            Assert.That(run.Health, Is.EqualTo(health - 4));
            Assert.That(run.Deck.Count, Is.EqualTo(5));
            Assert.That(run.CardRemovals, Is.EqualTo(1));
            Assert.That(run.CardRemovalQuote.Value.Block, Is.EqualTo(CardRemovalBlock.UsedThisVisit));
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

        private static ShopSettings FixtureShop(int cardPrice, int rerollPrice, int modificationPrice = 2,
            CardRemovalSettings removal = null)
        {
            // 10001(눈 +6): 상점 등급 가격과 카드 가격이 같아야 하므로 카드 가격을 cardPrice로 둔다.
            var card = FixtureCard(cardPrice);
            var cards = new ShopCardSettings(3, cardPrice, cardPrice, new[] { new ShopCardProduct(card) });
            return new ShopSettings(6, 5, 1, rerollPrice, 0, 0, new[] { new ShopProduct(1, ShopTier.Low) },
                new[] { modificationPrice, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, cards, removal);
        }

        // Resources 없이 코드로 만든 전투 데이터(실제 규칙값, 시작 덱은 공격 기본 카드 4장)라 헤드리스로 돈다.
        private static CombatData Balance()
        {
            var enemies = Enumerable.Range(0, 5).Select(index => new EnemyDefinition($"enemy-{index}", 1,
                (EnemyTier)index, 12, 2, 1, new[] { 1, 1, 2, 2, 3, 3 }));
            return new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), new EnemyCatalog(enemies, new[] { EnemyTier.Easy }),
                new[] { C10000(), C10100(), FixtureCard(6) }, new BattleSetup(new[] { "10000", "10000", "10000", "10000", "10000" }, 4));
        }

        private static CardDefinition FixtureCard(int price) => new CardDefinition("10001", CardTier.Normal, 3, price, true,
            new[] { A(1, CardEffect.Before(null, CardOp.Add(CardTarget.Self, 6))) });

        private sealed class ZeroRandom : Random
        {
            public override int Next(int maxValue) => 0;
        }
    }
}
