using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 아트 A-006 결과 스냅샷: BattleActionResult.DrawCountAtSubmit·DiscardCountAtSubmit·PileMoves(PileMove, PileMoveKind).
    /// 순서는 HandDiscarded → [Reshuffled] → Drawn → PlayedDiscarded. 고정 순서·난수 0(ConstantRandom)이라 재섞기 결과도 정해져 있다
    /// (버린 더미 [a, b, c]를 난수 0으로 섞으면 [b, c, a]). 전투 시작 섞기·시작 손패는 PileMoves에 없다(Hand로 읽는다).
    /// </summary>
    public sealed class PileMoveTests
    {
        // (종류, 카드 인스턴스 번호 또는 -1, Count, DrawCountAfter, DiscardCountAfter)
        private static (PileMoveKind Kind, int Card, int Count, int Draw, int Discard)[] Shape(BattleActionResult result) =>
            result.PileMoves.Select(move => (move.Kind, move.Card?.InstanceId ?? -1, move.Count, move.DrawCountAfter, move.DiscardCountAfter)).ToArray();

        private static BattleState Start(int deckSize, int manpower = 100000, int? health = null, int count = 1000)
        {
            var combat = BattleKit.Combat();
            return BattleKit.Start(combat, BattleKit.DiceEnemy(manpower, count), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                startingHealth: health, deck: Enumerable.Repeat(combat.GetCard("10000"), deckSize));
        }

        private const PileMoveKind D = PileMoveKind.HandDiscarded, R = PileMoveKind.Reshuffled, W = PileMoveKind.Drawn, P = PileMoveKind.PlayedDiscarded;

        [Test]
        public void ANormalSubmitListsDiscardsDrawsAndThePlayedCardWithTheCountsAfterEachMove()
        {
            var battle = Start(10); // 손패 0~3, 드로우 더미 4~9(6장), 버린 더미 0장

            var result = battle.PlayCard(1);

            Assert.That(result.DrawCountAtSubmit, Is.EqualTo(6));
            Assert.That(result.DiscardCountAtSubmit, Is.EqualTo(0));
            Assert.That(Shape(result), Is.EqualTo(new[]
            {
                (D, 0, 1, 6, 1), (D, 2, 1, 6, 2), (D, 3, 1, 6, 3),
                (W, 4, 1, 5, 3), (W, 5, 1, 4, 3), (W, 6, 1, 3, 3), (W, 7, 1, 2, 3),
                (P, 1, 1, 2, 4)
            }));
            var last = result.PileMoves.Last();
            Assert.That(last.DrawCountAfter, Is.EqualTo(battle.DrawCount), "the last move equals the state after the call");
            Assert.That(last.DiscardCountAfter, Is.EqualTo(battle.DiscardPile.Count));
            Assert.That(result.PileMoves.Where(move => move.Kind == W).Select(move => move.Card), Is.EqualTo(battle.Hand), "Drawn order = Hand order");
        }

        [Test]
        public void AFatalCostGivesAnEmptyListAndTheCountsFromBeforeTheCall()
        {
            var battle = Start(10, health: 6);
            battle.PlayCard(0); // 체력 3: 다음 제출(비용 3)이 치명적이다
            int draw = battle.DrawCount, discard = battle.DiscardPile.Count;
            var hand = battle.Hand.ToArray();

            var result = battle.PlayCard(2);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(result.PileMoves, Is.Empty);
            Assert.That(result.DrawCountAtSubmit, Is.EqualTo(draw));
            Assert.That(result.DiscardCountAtSubmit, Is.EqualTo(discard));
            Assert.That(battle.Hand, Is.EqualTo(hand));
        }

        // 주사위 1개짜리 카드(10000)라 조기 종료 경로가 아니다: 마지막(유일한) 주사위가 처치해도 남은 주사위가 없다. 조기 종료는 아래 AKillOnTheFirstDieOfATwoDiceCard….
        [Test]
        public void AKillByASingleDieCardIsNotTheEarlyStopPathAndShowsTheSameMovesAsANormalSubmit()
        {
            var normal = Start(10).PlayCard(1);
            var combat = BattleKit.Combat();
            var killing = BattleKit.Start(combat, BattleKit.DiceEnemy(1, 1), BattleKit.FlatDice(5), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 10));

            var result = killing.PlayCard(1);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(Shape(result), Is.EqualTo(Shape(normal)), "hand replacement and the played card discard happen even when the enemy dies");
            Assert.That(result.DrawCountAtSubmit, Is.EqualTo(normal.DrawCountAtSubmit));
            Assert.That(result.DiscardCountAtSubmit, Is.EqualTo(normal.DiscardCountAtSubmit));
        }

        // C-014 2항: 주사위 2개 카드가 첫 주사위에서 적을 처치하는 조기 종료 경로. 손패 교체와 낸 카드 버림은 굴림 전·후에 그대로 일어나 목록이 일반 제출과 같고,
        // 남은 주사위(2번)는 굴리지 않는다(평가 기록의 주사위 사용 수 1, 난수 소비 1회로 확인).
        [Test]
        public void AKillOnTheFirstDieOfATwoDiceCardStopsEarlyYetListsEveryMoveAndRollsNoLaterDie()
        {
            var twoDice = TestCards.Normal("20400", TestCards.A(1), TestCards.A(2));
            var combat = BattleKit.Combat(twoDice);
            var random = new ScriptedRandom(0); // 시작 섞기 없음(BattleKit.Start), 드로우 더미 6장이라 재섞기 없음 → 난수는 1번 주사위 굴림 하나뿐
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(3, 1000), BattleKit.FlatDice(5), random, 10,
                deck: Enumerable.Repeat(twoDice, 10));
            var normal = Start(10).PlayCard(1);

            var result = battle.PlayCard(1);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.CardStoppedEarly, Is.True, "the enemy died on die 1 of 2");
            Assert.That(result.Evaluation.Uses.Count, Is.EqualTo(1), "only die 1 was used");
            Assert.That(random.CallCount, Is.EqualTo(1), "die 2 was never rolled");
            Assert.That(random.Remaining, Is.Zero);
            Assert.That(Shape(result), Is.EqualTo(Shape(normal)), "HandDiscarded ×3, Drawn ×4, PlayedDiscarded — same as a normal submit");
            Assert.That(result.PileMoves.Count(move => move.Kind == D), Is.EqualTo(3));
            Assert.That(result.PileMoves.Count(move => move.Kind == W), Is.EqualTo(4));
            Assert.That(result.PileMoves.Last().Kind, Is.EqualTo(P));
        }

        [Test]
        public void ADeathFromTheCounterattackAfterTheCardStillHasTheFullMoveList()
        {
            // 비용 결제 사망(빈 목록)과 다르다: 카드를 낸 뒤 적 반격(카운트 1, 면 50)으로 죽어도 손패 교체와 낸 카드 버림은 이미 끝나 목록이 채워진다.
            var combat = BattleKit.Combat();
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1, face: 50), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 10));
            var normal = Start(10).PlayCard(1);

            var result = battle.PlayCard(1);

            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(Shape(result), Is.EqualTo(Shape(normal)), "the same moves as a surviving submit");
            Assert.That(result.PileMoves.Count, Is.EqualTo(8));
            Assert.That(result.DrawCountAtSubmit, Is.EqualTo(6));
            Assert.That(result.DiscardCountAtSubmit, Is.EqualTo(0));
        }

        [Test]
        public void APassHasNoMovesAndTheCountsAreTheCurrentOnes()
        {
            var battle = Start(10);
            battle.PlayCard(0);
            int draw = battle.DrawCount, discard = battle.DiscardPile.Count;

            var pass = battle.Pass();

            Assert.That(pass.PileMoves, Is.Empty);
            Assert.That(pass.DrawCountAtSubmit, Is.EqualTo(draw));
            Assert.That(pass.DiscardCountAtSubmit, Is.EqualTo(discard));
        }

        [Test]
        public void TwoLeftInTheDrawPileAreDrawnFirstThenTheDiscardIsReshuffledWithTheDiscardedHandForTheOtherTwo()
        {
            var battle = Start(10);
            battle.PlayCard(1); // 손패 4~7, 드로우 더미 8, 9(2장), 버린 더미 0, 2, 3, 1(d = 4장)
            Assert.That(battle.DrawCount, Is.EqualTo(2));
            int d = battle.DiscardPile.Count;

            var result = battle.PlayCard(0); // 카드 4를 낸다

            Assert.That(result.DrawCountAtSubmit, Is.EqualTo(2));
            Assert.That(result.DiscardCountAtSubmit, Is.EqualTo(d));
            // 버린 더미 [0, 2, 3, 1] + 안 낸 손패 5, 6, 7 = 7장(d + 3)을 섞어 [2, 3, 1, 5, 6, 7, 0]로 만든 뒤 위에서 2장(2, 3).
            Assert.That(Shape(result), Is.EqualTo(new[]
            {
                (D, 5, 1, 2, 5), (D, 6, 1, 2, 6), (D, 7, 1, 2, 7),
                (W, 8, 1, 1, 7), (W, 9, 1, 0, 7),
                (R, -1, d + 3, 7, 0),
                (W, 2, 1, 6, 0), (W, 3, 1, 5, 0),
                (P, 4, 1, 5, 1)
            }));
            Assert.That(Shape(result).Count(move => move.Kind == R), Is.EqualTo(1), "one reshuffle only");
        }

        [Test]
        public void AfterTheReshuffleTheJustDiscardedInstancesAreDrawnAgain()
        {
            var battle = Start(5); // 손패 0~3, 드로우 더미 4
            var result = battle.PlayCard(0);

            var discarded = result.PileMoves.Where(move => move.Kind == D).Select(move => move.Card.InstanceId).ToArray();
            var drawn = result.PileMoves.Where(move => move.Kind == W).Select(move => move.Card.InstanceId).ToArray();

            Assert.That(discarded, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(drawn, Is.EqualTo(new[] { 4, 2, 3, 1 }), "the old pile card first, then the reshuffled just-discarded ones");
            Assert.That(drawn.Intersect(discarded), Is.EquivalentTo(discarded), "the same instances come straight back");
            Assert.That(drawn, Has.No.Member(0), "the played instance is never drawn");
            Assert.That(result.PileMoves.Single(move => move.Kind == R).Count, Is.EqualTo(3));
        }

        [Test]
        public void ALaterActionNeverChangesAnEarlierResult()
        {
            var battle = Start(10, count: 2); // 두 번째 제출 뒤 적 턴이 온다
            var first = battle.PlayCard(1);
            var shape = Shape(first);
            int draw = first.DrawCountAtSubmit, discard = first.DiscardCountAtSubmit;

            battle.PlayCard(0);
            battle.PlayCard(0);
            battle.Pass();

            Assert.That(Shape(first), Is.EqualTo(shape));
            Assert.That(first.DrawCountAtSubmit, Is.EqualTo(draw));
            Assert.That(first.DiscardCountAtSubmit, Is.EqualTo(discard));
        }

        [Test]
        public void ThePileMovesListIsAFrozenCopyNotALiveViewAndCannotBeWrittenThrough()
        {
            var battle = Start(10);
            var result = battle.PlayCard(1);

            Assert.That(result.PileMoves, Is.Not.InstanceOf<PileMove[]>(), "the backing array is not handed out");
            var asList = result.PileMoves as IList<PileMove>;
            Assert.That(asList == null || asList.IsReadOnly, Is.True);
            if (asList != null)
                Assert.Throws<NotSupportedException>(() => asList[0] = default);
Assert.That(result.PileMoves, Is.InstanceOf<System.Collections.ObjectModel.ReadOnlyCollection<PileMove>>(), "wrapped with Array.AsReadOnly, not the raw array");            var asCollection = (ICollection<PileMove>)result.PileMoves;            Assert.Throws<NotSupportedException>(() => asCollection.Add(default));            Assert.Throws<NotSupportedException>(() => asCollection.Clear());            // 빈 목록(패스·결제 사망)도 같은 읽기 전용 목록이다(공유 인스턴스를 바꿔 다른 결과를 오염시킬 수 없다).            var emptyAsCollection = (ICollection<PileMove>)Start(10).Pass().PileMoves;            Assert.Throws<NotSupportedException>(() => emptyAsCollection.Add(default));
            // 뒤 행동이 더미를 바꿔도 목록 길이·내용은 그대로(살아 있는 더미를 가리키지 않는다).
            int count = result.PileMoves.Count;
            battle.PlayCard(0);
            Assert.That(result.PileMoves.Count, Is.EqualTo(count));
        }

        [Test]
        public void ASmallDeckThatRunsOutHasNoFakeReshuffleAndTheDrawnListIsShort()
        {
            var battle = Start(4); // 손패 0~3, 드로우 더미 0장
            var result = battle.PlayCard(0);

            Assert.That(Shape(result), Is.EqualTo(new[]
            {
                (D, 1, 1, 0, 1), (D, 2, 1, 0, 2), (D, 3, 1, 0, 3),
                (R, -1, 3, 3, 0),
                (W, 2, 1, 2, 0), (W, 3, 1, 1, 0), (W, 1, 1, 0, 0),
                (P, 0, 1, 0, 1)
            }), "three drawn (not four) and exactly one real reshuffle of three cards");
            Assert.That(result.PileMoves.Count(move => move.Kind == R && move.Count == 0), Is.Zero);
        }

        [Test]
        public void ADrawThatRunsDryAfterTheLastCardRecordsNoSecondReshuffleAndNeverACountZeroOne()
        {
            // 손패 2장짜리 데이터에 덱 2장: 0번을 내면 안 낸 1장이 버린 더미로 갔다가(Count 1의 진짜 섞기) 바로 다시 뽑히고, 둘째 뽑기는 두 더미가 비어 기록 없이 멈춘다.
            var catalog = new[] { TestCards.C10000(), TestCards.C10100() };
            var combat = new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), BattleKit.Combat().Enemies, catalog,
                new BattleSetup(new[] { "10000", "10000", "10000" }, 2));
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: new[] { combat.GetCard("10000"), combat.GetCard("10000") });

            var result = battle.PlayCard(0);

            Assert.That(Shape(result), Is.EqualTo(new[]
            {
                (D, 1, 1, 0, 1),
                (R, -1, 1, 1, 0),
                (W, 1, 1, 0, 0),
                (P, 0, 1, 0, 1)
            }));
            Assert.That(result.PileMoves.Where(move => move.Kind == R).All(move => move.Count > 0), Is.True, "no Count 0 reshuffle");
        }

        [Test]
        public void AOneCardDeckEndsTheDrawWithoutAnyReshuffleRecord()
        {
            var catalog = new[] { TestCards.C10000(), TestCards.C10100() };
            var combat = new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), BattleKit.Combat().Enemies, catalog,
                new BattleSetup(new[] { "10000", "10000" }, 1));
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(100000, 1000), BattleKit.FlatDice(1), new ConstantRandom(), 10,
                deck: new[] { combat.GetCard("10000") }); // 시작 덱 데이터는 손패 + 1장 이상이지만 BattleState는 작은 덱도 받는다

            var result = battle.PlayCard(0);

            Assert.That(Shape(result), Is.EqualTo(new[] { (P, 0, 1, 0, 1) }), "both piles were empty, so nothing was drawn or reshuffled");
            Assert.That(battle.Hand, Is.Empty);
        }
    }
}
