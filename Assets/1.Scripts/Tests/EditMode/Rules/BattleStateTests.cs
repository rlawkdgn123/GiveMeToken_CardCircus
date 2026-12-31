using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 전투 연결(T105): 시작 덱 id → 손패, 카드 결제·평가기 호출·카운트·적 행동·승리. 데이터는 <see cref="BattleKit"/>의 손으로 만든 값이라 Resources가 필요 없다.
    /// 방어도 규칙(PlayerBlock·EnemyBlock·오버킬)은 BlockRulesTests, 보스 전환은 BossBattleTests.
    /// </summary>
    public sealed class BattleStateTests
    {
        [Test]
        public void StartingDeckComesFromTheDataIdsAndTheOpeningHandIsTheFirstFourCards()
        {
            var combat = BattleKit.Combat();
            var ids = new[] { "10000", "10000", "10000", "10100", "10100", "10100" };
            Assert.That(combat.BattleSetup.StartingDeck, Is.EqualTo(ids));
            Assert.That(combat.BattleSetup.StartingDeckCount, Is.EqualTo(6));
            Assert.That(combat.CreateStartingDeck().Select(card => card.Id), Is.EqualTo(ids));
            Assert.That(combat.CreateStartingDeck().All(card => card.IsBasic && !card.Removable), Is.True);

            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 3), BattleKit.FlatDice(1), new ConstantRandom(), 10);
            Assert.That(battle.Hand.Select(card => card.Definition.Id), Is.EqualTo(new[] { "10000", "10000", "10000", "10100" }));
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(battle.DrawPileCards.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 5 }));
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.EnemyBlock, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void CombatDataRejectsAStartingDeckCardThatIsNotInTheCatalogAndDuplicateCardIds()
        {
            var rows = BattleKit.Combat().Enemies.All;
            var catalog = new[] { TestCards.C10000(), TestCards.C10100() };
            var enemies = new EnemyCatalog(rows, new[] { EnemyTier.Easy });
            var rules = new CombatRules(30, 10, 50, 1, 5, 2);

            Assert.Throws<ArgumentException>(() =>
                new CombatData(rules, enemies, catalog, new BattleSetup(new[] { "10000", "99999" }, 1)));
            Assert.Throws<ArgumentException>(() => new CombatData(rules, enemies, catalog.Concat(new[] { TestCards.C10000() })));
            Assert.Throws<ArgumentException>(() => new BattleSetup(Array.Empty<string>(), 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BattleSetup(new[] { "10000" }, 2));

            var data = new CombatData(rules, enemies, catalog, new BattleSetup(new[] { "10000", "10100", "10100" }, 2));
            Assert.That(data.FindCard("10100"), Is.SameAs(catalog[1]));
            Assert.That(data.FindCard("nope"), Is.Null);
            Assert.Throws<ArgumentException>(() => data.GetCard("nope"));
        }

        [Test]
        public void BaseAttackCardPaysThenRollsOnlyDieOneAndAddsTheBossBonusToTheResultAndCountsOnce()
        {
            var combat = BattleKit.Combat();
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (3) → 지금 (0,0,3), 호출 수 1 → 3.
            // 새 드로우 규칙: 뽑기가 평가보다 먼저라 드로우 더미 2장 뒤 버린 더미(3장) 섞기 난수 2개(상한 3, 2)가 먼저 나가고 주사위 굴림이 그다음이다.
            var random = new ScriptedRandom(0, 0, 3);
            var dice = new[]
            {
                new SixSidedDie(Enumerable.Range(10, SixSidedDie.FaceCount)),
                new SixSidedDie(Enumerable.Range(20, SixSidedDie.FaceCount)),
                new SixSidedDie(Enumerable.Range(30, SixSidedDie.FaceCount)),
                new SixSidedDie(Enumerable.Range(40, SixSidedDie.FaceCount))
            };
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 3), dice, random, 50, baseCardFaceBonus: 2);
            random.OnNext = () =>
            {
                Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(27)), "the cost is paid before the roll");
                Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(100)));
                Assert.That(battle.RemainingEnemyCount, Is.EqualTo(3));
            };

            var result = battle.PlayCard(0);

            var use = (CardDieUse)result.Evaluation.Entries.Single();
            Assert.That((use.DieNumber, use.Pass, use.Kind), Is.EqualTo((1, 0, CardDieKind.Attack)));
            Assert.That(use.RawValue, Is.EqualTo(new BigInteger(13)));
            Assert.That(use.FinalValue, Is.EqualTo(new BigInteger(13)), "the boss bonus is not part of the eye");
            Assert.That(use.Amount, Is.EqualTo(new BigInteger(15)), "13 + 2");
            Assert.That(use.Blocked, Is.EqualTo(BigInteger.Zero));
            Assert.That(use.Unblocked, Is.EqualTo(new BigInteger(15)));
            Assert.That(result.PlayerRolls, Is.EqualTo(new BigInteger[] { 13 }));
            Assert.That(result.CardDiceCount, Is.EqualTo(1));
            Assert.That(result.CardStoppedEarly, Is.False);
            Assert.That(result.PaidCost, Is.EqualTo(3));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(15)));
            Assert.That(result.CardUnblocked, Is.EqualTo(new BigInteger(15)));
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.EnemyAttackRolls, Is.Empty);
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(85)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(2));
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 5, 2, 3 }),
                "the whole hand is replaced: the two draw-pile cards first, then two from the reshuffled discard (1, 2, 3 → 2, 3, 1)");
            Assert.That(battle.DiscardPile.Select(card => card.InstanceId), Is.EqualTo(new[] { 0 }), "the played card is discarded last");
            Assert.That(random.Bounds, Is.EqualTo(new[] { 3, 2, 6 }));
        }

        [Test]
        public void BaseGuardCardAddsTheBossBonusToItsBlockAndDoesNotDamageTheEnemy()
        {
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 3), BattleKit.FlatDice(4), new ConstantRandom(), 10,
                baseCardFaceBonus: 2);
            int guardIndex = battle.Hand.ToList().FindIndex(card => card.Definition.Id == "10100");

            var result = battle.PlayCard(guardIndex);

            Assert.That(result.CardBlockGained, Is.EqualTo(new BigInteger(6)), "4 + 2");
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(6)));
            Assert.That(result.PlayerBlockAfterCard, Is.EqualTo(new BigInteger(6)));
            Assert.That(result.CardDamage, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(100)));
        }

        [Test]
        public void EmptyDrawPileShufflesDiscardAndDrawsImmediately()
        {
            var combat = BattleKit.Combat();
            var random = new ScriptedRandom(Enumerable.Repeat(0, 13).ToArray());
            var deck = Enumerable.Repeat(combat.GetCard("10000"), 5);
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 10), BattleKit.FlatDice(1), random, 10, deck: deck);

            Assert.That(battle.DrawCount, Is.EqualTo(1));
            Assert.That(random.CallCount, Is.Zero);
            battle.PlayCard(0);
            // 남은 드로우 더미(4번)를 먼저 뽑고, 비면 버린 더미(1, 2, 3)를 섞어(0 난수 → 2, 3, 1) 이어서 뽑는다. 낸 0번은 섞기에 끼지 않는다.
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 2, 3, 1 }));
            Assert.That(battle.DiscardPile.Select(card => card.InstanceId), Is.EqualTo(new[] { 0 }));
            Assert.That(battle.DrawCount, Is.Zero);
            Assert.That(random.Bounds.Take(2), Is.EqualTo(new[] { 3, 2 }), "the shuffle draws come before the dice roll");
        }

        [Test]
        public void DrawPileCardsListsTheRemainingDrawPileInActualDrawOrderAsASnapshot()
        {
            var combat = BattleKit.Combat();
            var random = new ScriptedRandom(Enumerable.Repeat(0, 10).ToArray());
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 10), BattleKit.FlatDice(1), random, 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 7));

            var opening = battle.DrawPileCards;
            Assert.That(opening.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 5, 6 }));
            Assert.That(battle.DrawCount, Is.EqualTo(3));

            battle.PlayCard(0);
            Assert.That(battle.Hand.Take(3).Select(card => card.InstanceId), Is.EqualTo(opening.Select(card => card.InstanceId)),
                "the draw pile is drawn first, index 0 first");
            Assert.That(battle.DrawPileCards.Select(card => card.InstanceId), Is.EqualTo(new[] { 3, 1 }),
                "the old pile is gone, the rest is the reshuffled discard (1, 2, 3 → 2, 3, 1) minus the one drawn");
            Assert.That(opening.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 5, 6 }), "earlier result is a snapshot");

            var all = battle.DrawPileCards.Concat(battle.Hand).Concat(battle.DiscardPile).Select(card => card.InstanceId);
            Assert.That(all.OrderBy(id => id), Is.EqualTo(Enumerable.Range(0, 7)));
        }

        [TestCase(3, 0)]
        [TestCase(2, -1)]
        public void FatalPaymentIsPreviewedAndEndsBattleBeforeAnyOtherProcessing(int startingHealth, int remainingHealth)
        {
            var combat = BattleKit.Combat();
            var random = new ScriptedRandom();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 1), BattleKit.FlatDice(20), random, 10,
                startingHealth: startingHealth);
            var hand = battle.Hand.ToArray();
            var preview = battle.PreviewCard(0);

            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(preview.Cost, Is.EqualTo(3));
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(remainingHealth)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(startingHealth)));

            var result = battle.PlayCard(0);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(result.PaidCost, Is.EqualTo(3));
            Assert.That(result.Evaluation.Entries, Is.Empty, "no dice are rolled");
            Assert.That(result.PlayerRolls, Is.Empty);
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.VictoryReward, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(remainingHealth)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(100)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(battle.Hand, Is.EqualTo(hand));
            Assert.That(battle.DiscardPile, Is.Empty);
            Assert.That(random.CallCount, Is.Zero);
            Assert.Throws<InvalidOperationException>(() => battle.Pass());
        }

        [Test]
        public void EffectlessCardsStillPlayBecauseEveryCardHasDice()
        {
            // 00번 카드(20000 등)는 효과만 없다. 주사위는 있으니 공이면 눈만큼 피해, 수면 눈만큼 방어도다.
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.A(1), TestCards.G(2)));
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 3), BattleKit.FlatDice(4, 5, 1, 1), new ConstantRandom(), 10,
                deck: new[] { combat.GetCard("20000"), combat.GetCard("10000"), combat.GetCard("10000"), combat.GetCard("10000") });

            Assert.That(battle.PreviewCard(0).HasSupportedEffect, Is.True);
            var result = battle.PlayCard(0);

            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.CardBlockGained, Is.EqualTo(new BigInteger(5)));
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(5)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(96)));
        }

        [Test]
        public void AtUnitLeverageEnemyDamageEqualsSumOfRecordedRollsForCardAndPass()
        {
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0,5,0,2,3,4,2) → 지금 (0,0,0,5,0,2,3,4,2), 상한 목록 6×7 → 3,2,6×7.
            // 앞의 0, 0은 카드를 낼 때 먼저 하는 버린 더미 섞기(상한 3, 2, 새 드로우 규칙).
            var random = new ScriptedRandom(0, 0, 0, 5, 0, 2, 3, 4, 2);
            var enemy = new EnemyDefinition("enemy-test", 1, EnemyTier.Easy, 100, 1, 3, new[] { 1, 1, 2, 2, 3, 3 });
            var battle = BattleKit.Start(BattleKit.Combat(), enemy, BattleKit.FlatDice(1), random, 10);
            var card = battle.PlayCard(0);
            var pass = battle.Pass();

            Assert.That(card.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3, 1, 2 }));
            Assert.That(pass.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 2, 3, 2 }));
            foreach (var result in new[] { card, pass })
            {
                var total = result.EnemyAttackRolls.Aggregate(BigInteger.Zero, (sum, face) => sum + face);
                Assert.That(result.EnemyHitTotal, Is.EqualTo(total));
                Assert.That(result.EnemyDamage, Is.EqualTo(total));
                Assert.That(result.EnemyBlockedByPlayer, Is.EqualTo(BigInteger.Zero));
                Assert.That(result.EnemyHealthLost, Is.EqualTo(total));
            }
            Assert.That(battle.IncomingDamage, Is.EqualTo(card.EnemyDamage + pass.EnemyDamage));
            Assert.That(random.Bounds, Is.EqualTo(new[] { 3, 2 }.Concat(Enumerable.Repeat(6, 7))));
        }

        [Test]
        public void PassKeepsActualEnemyFacesInOrderBeforeApplyingLeverageToTheirSum()
        {
            var random = new ScriptedRandom(5, 0, 2, 1, 1, 1);
            var enemy = new EnemyDefinition("enemy-test", 1, EnemyTier.Easy, 100, 3, 3, new[] { 1, 1, 2, 2, 3, 3 });
            var battle = BattleKit.Start(BattleKit.Combat(), enemy, BattleKit.FlatDice(1), random, 11);
            var first = battle.Pass();
            var second = battle.Pass();

            Assert.That(first.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3, 1, 2 }));
            Assert.That(first.EnemyHitTotal, Is.EqualTo(new BigInteger(6)));
            Assert.That(first.EnemyDamage, Is.EqualTo(new BigInteger(7)), "ceil(6 × 1.1)");
            Assert.That(second.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 1, 1, 1 }));
            Assert.That(second.EnemyDamage, Is.EqualTo(new BigInteger(4)), "ceil(3 × 1.1)");
            Assert.That(random.CallCount, Is.EqualTo(6));
        }

        [Test]
        public void PassImmediatelyAttacksAndResetsCountWithNoOtherChanges()
        {
            var combat = BattleKit.Combat();
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0,5,5) → 지금 (0,0,0,5,5).
            var random = new ScriptedRandom(0, 0, 0, 5, 5); // 앞의 0, 0은 카드를 낼 때의 버린 더미 섞기
            var enemy = new EnemyDefinition("enemy-test", 1, EnemyTier.Easy, 100, 3, 2, new[] { 1, 1, 2, 2, 3, 3 });
            var battle = BattleKit.Start(combat, enemy, BattleKit.FlatDice(1), random, 11,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 6));
            battle.PlayCard(0);
            var hand = battle.Hand.ToArray();
            var discarded = battle.DiscardPile.ToArray();

            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(2));
            var result = battle.Pass();
            Assert.That(result.Card, Is.Null);
            Assert.That(result.PaidCost, Is.Zero);
            Assert.That(result.Evaluation.Entries, Is.Empty);
            Assert.That(result.PlayerRolls, Is.Empty);
            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(7)), "ceil((3 + 3) × 1.1)");
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(30 - 3 - 7)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(3));
            Assert.That(battle.Hand, Is.EqualTo(hand));
            Assert.That(battle.DiscardPile, Is.EqualTo(discarded));
            Assert.That(battle.DrawCount, Is.EqualTo(1));
            Assert.That(random.CallCount, Is.EqualTo(5));
        }

        [Test]
        public void CountZeroAfterNonlethalCardMakesEnemyAttackAndCanEndBattle()
        {
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0,5) → 지금 (0,0,0,5).
            var random = new ScriptedRandom(0, 0, 0, 5); // 앞의 0, 0은 카드를 낼 때의 버린 더미 섞기
            var enemy = new EnemyDefinition("enemy-test", 1, EnemyTier.Easy, 100, 1, 1, new[] { 1, 1, 2, 2, 3, 3 });
            var battle = BattleKit.Start(BattleKit.Combat(), enemy, BattleKit.FlatDice(1), random, 15, startingHealth: 7);
            var result = battle.PlayCard(0);

            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(5)), "ceil(3 × 1.5)");
            Assert.That(result.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3 }));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(7 - 3 - 5)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
        }

        [Test]
        public void KillingCardDiscardsAndDrawsBeforeVictoryAndPreventsEnemyAction()
        {
            var combat = BattleKit.Combat();
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0) → 지금 (0,0,0).
            var random = new ScriptedRandom(0, 0, 0); // 앞의 0, 0은 카드를 낼 때의 버린 더미 섞기, 마지막이 주사위 굴림
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(6, 1), BattleKit.FlatDice(7), random, 11,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 5));

            var result = battle.PlayCard(0);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.EnemyAttackRolls, Is.Empty);
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.DidOverkill, Is.True, "7 unblocked damage > 6 manpower at the start of the card");
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(13)), "ceil((6 + 5) × 1.1) = 13");
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(30 - 3 + 13)));
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 2, 3, 1 }));
            Assert.That(battle.DiscardPile.Select(card => card.InstanceId), Is.EqualTo(new[] { 0 }));
            Assert.That(battle.RemainingEnemyCount, Is.Zero);
            Assert.Throws<InvalidOperationException>(() => battle.PlayCard(0));
        }

        [Test]
        public void ExactKillIsNotAnOverkillAndPaysOnlyTheBaseReward()
        {
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(7, 1), BattleKit.FlatDice(7), new ConstantRandom(), 10);

            var result = battle.PlayCard(0);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.DidOverkill, Is.False);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(7)));
            Assert.That(battle.DidOverkill, Is.False);
        }

        [Test]
        public void ARerollStackRerollsTheMinimumFaceBeforeTheCardEffectsSeeIt()
        {
            // 재굴림 스택 보상(T-보상)은 편(플레이어)의 굴림 안에 있고 평가기와 무관하다.
            var combat = BattleKit.Combat();
            var dice = Enumerable.Range(1, 4)
                .Select(min => new SixSidedDie(new[] { min, min, min + 1, min + 2, min + 3, min + 4 })).ToArray();
            var card = TestCards.Normal("reroll-test",
                TestCards.A(1, CardEffect.Before(CardCondition.Odd(CardValue.Cur(CardDieRef.Self)), CardOp.Mul(CardTarget.Next, 2))),
                TestCards.A(2));
            combat = BattleKit.Combat(card);
            // 1번 주사위: 인덱스 1 → 최솟값 1 → 재굴림(인덱스 0 → 1). 2번: 인덱스 0 → 2(최솟값) → 재굴림(인덱스 5 → 6).
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (1,0,0,5) → 지금 (0,0,1,0,0,5).
            // 앞의 0, 0은 카드를 낼 때의 버린 더미 섞기(덱이 4장이라 드로우 더미가 비어 있다).
            var random = new ScriptedRandom(0, 0, 1, 0, 0, 5);
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(1000, 3), dice, random, 10,
                deck: Enumerable.Repeat(card, 4), startingRerollStacks: 2);

            var result = battle.PlayCard(0);

            Assert.That(result.PlayerRolls, Is.EqualTo(new BigInteger[] { 1, 6 }));
            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(new BigInteger[] { 1, 12 }), "the odd die 1 doubles die 2");
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(13)), "1 + 12");
            Assert.That(result.Rerolls.Select(roll => roll.DieNumber), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(result.Rerolls.Select(roll => roll.InitialFace), Is.EqualTo(new BigInteger[] { 1, 2 }));
            Assert.That(result.Rerolls.Select(roll => roll.FinalFace), Is.EqualTo(new BigInteger[] { 1, 6 }));
            Assert.That(result.Rerolls.Select(roll => roll.StacksBefore), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(result.Rerolls.Select(roll => roll.StacksAfter), Is.EqualTo(new[] { 1, 0 }));
            Assert.That(battle.RemainingRerollStacks, Is.Zero);
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void CardsFromTheCatalogAreUsedAsIsAndNoBaseCardObjectIsSubstituted()
        {
            var combat = BattleKit.Combat();
            var custom = TestCards.C10000();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100, 5), BattleKit.FlatDice(2), new ConstantRandom(), 10,
                deck: new[] { custom, custom, custom, custom });

            Assert.That(battle.Hand.All(card => ReferenceEquals(card.Definition, custom)), Is.True);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Test]
        public void DebugWinTakesTheNormalVictoryCalculationWithoutOverkillAndIgnoresEnemyBlock()
        {
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1), TestCards.G(2)));
            var spec = BattleKit.DeckSpec(5, new[] { "20000", "20000" }, refill: 3);
            var battle = BattleKit.Start(combat, BattleKit.DeckEnemy(40, spec), BattleKit.FlatDice(1), new ConstantRandom(), 12);
            battle.Pass(); // 적 방어도 10을 쌓게 한다
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(10)));
            var health = battle.PlayerHealth;

            Assert.That(battle.DebugWin(), Is.True);

            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(battle.EnemyManpower, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(10)), "the block is ignored, not consumed");
            Assert.That(battle.DidOverkill, Is.False);
            Assert.That(battle.VictoryReward, Is.EqualTo(combat.Rules.VictoryReward(40, 40, 40, 12)));
            Assert.That(battle.VictoryReward, Is.EqualTo(new BigInteger(48)), "ceil(40 × 1.2), no overkill bonus");
            Assert.That(battle.PlayerHealth, Is.EqualTo(health + 48));
            Assert.That(battle.DebugWin(), Is.False, "only while the battle is ongoing");
        }

        [Test]
        public void DebugWinInAnEventBattleGivesNoRewardAndDebugSetHealthKeepsTheDead()
        {
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(40, 3), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                grantsVictoryReward: false);
            battle.DebugSetHealth(999);
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(999)));
            Assert.Throws<ArgumentOutOfRangeException>(() => battle.DebugSetHealth(0));

            Assert.That(battle.DebugWin(), Is.True);
            Assert.That(battle.VictoryReward, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(999)));

            var dead = BattleKit.Start(combat, BattleKit.DiceEnemy(40, 3), BattleKit.FlatDice(1), new ConstantRandom(), 10, startingHealth: 1);
            dead.PlayCard(0);
            Assert.That(dead.Status, Is.EqualTo(BattleStatus.Dead));
            dead.DebugSetHealth(50);
            Assert.That(dead.PlayerHealth, Is.EqualTo(new BigInteger(-2)), "a dead battle keeps its health");
            Assert.That(dead.DebugWin(), Is.False);
        }
#endif
    }
}
