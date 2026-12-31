using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using NUnit.Framework;
using C = Game.Core.Combat.CardCondition;
using F = Game.Core.Combat.CardEffect;
using O = Game.Core.Combat.CardOp;
using V = Game.Core.Combat.CardValue;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 공용 카드 평가기(CARD_SET_1 6절)의 단위 테스트. 6-7 고정 굴림 7건은 정확 일치, 나머지는 원문 규칙을 짧게 검증한다.
    /// 편은 <see cref="TestSide"/>(굴림 순서 고정, 면 1~6, 방어도 0에서 시작)다.
    /// </summary>
    public sealed class CardEvaluatorTests
    {
        private static CardEvaluation Run(CardDefinition card, TestSide side) => CardEvaluator.Resolve(card, side);

        private static BigInteger[] Big(params int[] values) => values.Select(value => (BigInteger)value).ToArray();

        // ---- 6-7 확인용 고정 사례 ----

        [Test]
        public void Fixed_10004_ReuseTwice()
        {
            var side = new TestSide(1, 1, 3);
            var result = Run(C10004(), side);

            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(5)));
            Assert.That(side.DamageCalls, Is.EqualTo(Big(1, 1, 3)));
            Assert.That(result.Uses.Select(use => use.Pass), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(side.RemainingRolls, Is.EqualTo(0));
        }

        [Test]
        public void Fixed_20007_MinFaceReservesPlusTenThenMaxOriginalReuses()
        {
            var side = new TestSide(1, 6, 3);
            var result = Run(C20007(), side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(1, 16, 13)));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(30)));
            Assert.That(result.Uses[1].RawValue, Is.EqualTo(new BigInteger(6)));
            Assert.That(result.Uses[1].FinalValue, Is.EqualTo(new BigInteger(16)));
            Assert.That(result.Uses[2].RawValue, Is.EqualTo(new BigInteger(3)));
            Assert.That(side.RemainingRolls, Is.EqualTo(0));
        }

        [Test]
        public void Fixed_20206_BlockBeforeTheDamageDieCountsAndHalvesAfterExtraDamage()
        {
            var side = new TestSide(2, 4);
            var result = Run(C20206(), side);

            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(12)));
            Assert.That(side.DamageCalls, Is.EqualTo(Big(4, 8)));
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.Entries.Select(entry => entry.GetType()),
                Is.EqualTo(new[] { typeof(CardDieUse), typeof(CardDieUse), typeof(CardEvent), typeof(CardEvent) }));
            Assert.That(result.Events.Select(e => e.Kind), Is.EqualTo(new[] { CardEventKind.ExtraDamage, CardEventKind.HalveBlock }));
            Assert.That(result.OwnBlockAfter, Is.EqualTo(new BigInteger(4)));
        }

        [Test]
        public void Fixed_30601_FirstUseOnlyReusesForEachSmallerEarlierEye()
        {
            var side = new TestSide(2, 3, 5, 1, 6);
            var result = Run(C30601(), side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(5, 1, 6)));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(12)));
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(5)));
            Assert.That(side.RemainingRolls, Is.EqualTo(0));
        }

        [Test]
        public void Fixed_30607_FacesConditionsHalveTheLastDieOnce()
        {
            var side = new TestSide(3, 5, 5);
            var result = Run(C30607(), side);

            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(8)));
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.Uses[2].RawValue, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.Uses[2].FinalValue, Is.EqualTo(new BigInteger(8)));
        }

        [Test]
        public void Fixed_40004_ZeroDamageDiceStillHitAndLostEyesTriggerTwoReuses()
        {
            var side = new TestSide(6, 6, 6, 4, 2, 5);
            var result = Run(C40004(), side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(0, 0, 0, 4, 2, 5)));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(11)));
            Assert.That(side.RemainingRolls, Is.EqualTo(0));
        }

        [Test]
        public void Fixed_40801_OriginalEyesDecideZeroingAndNoReuseWhenNotAllDistinct()
        {
            var side = new TestSide(4, 4, 2, 6);
            var result = Run(C40801(), side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(0, 2, 6)));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(8)));
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.Uses.Count, Is.EqualTo(4));
            Assert.That(side.RemainingRolls, Is.EqualTo(0));
        }

        // ---- 원문 규칙 ----

        [Test]
        public void Reroll_RepeatsWhileTheConditionHoldsUpToTheMaximum()
        {
            var stuck = new TestSide(0, 0, 0, 9);
            var result = Run(C10003(), stuck);
            Assert.That(result.DamageDealt, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.Uses[0].Rerolls.Select(reroll => (reroll.Before, reroll.After)),
                Is.EqualTo(new[] { (BigInteger.Zero, BigInteger.Zero), (BigInteger.Zero, BigInteger.Zero) }));
            Assert.That(stuck.RemainingRolls, Is.EqualTo(1), "최대 2회 재굴림 뒤에는 더 굴리지 않는다");

            var escapes = new TestSide(0, 4);
            result = Run(C10003(), escapes);
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.Uses[0].Rolls, Is.EqualTo(Big(0)));
            Assert.That(result.Uses[0].Rerolls.Single().After, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.Uses[0].RawValue, Is.EqualTo(new BigInteger(4)), "원래 눈은 재굴림 뒤 값");
            Assert.That(result.Uses[0].RerollCount, Is.EqualTo(1));
            Assert.That(result.Uses[0].RerollBeforeValues, Is.EqualTo(Big(0)));
            Assert.That(result.Card.Id, Is.EqualTo("10003"));

            var twice = Run(C10003(), new TestSide(0, 0, 5));
            Assert.That(twice.Uses[0].RerollCount, Is.EqualTo(2));
            Assert.That(twice.Uses[0].RerollBeforeValues, Is.EqualTo(Big(0, 0)));
        }

        [Test]
        public void RerollRecordKeepsTheIndividualRollsOfAMaxOfDie()
        {
            // 두 번 굴려 큰 값, 눈이 0이면 재굴림 1회: 처음 (0, 0) → 재굴림 (3, 5) 중 5.
            var card = Normal("rmax", A(1, CardRoll.MaxOf(2), F.Before(C.Eq(V.Cur(Self), 0), O.Reroll(1))));
            var side = new TestSide(0, 0, 3, 5);
            var result = Run(card, side);

            Assert.That(result.Uses[0].Rolls, Is.EqualTo(Big(0, 0)));
            Assert.That(result.Uses[0].Rerolls.Single().Rolls, Is.EqualTo(Big(3, 5)));
            Assert.That(result.Uses[0].Rerolls.Single().After, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(5)));
        }

        [Test]
        public void DiceRollModeAndCountArePublic()
        {
            Assert.That(C10105().Dice[0].Roll.Mode, Is.EqualTo(CardRollMode.MaxOf));
            Assert.That(C10105().Dice[0].Roll.Count, Is.EqualTo(2));
            Assert.That(C40102().Dice[3].Roll.Mode, Is.EqualTo(CardRollMode.MinOf));
            Assert.That(C40102().Dice[3].Roll.Count, Is.EqualTo(3));
            Assert.That(C10004().Dice[0].Roll.Mode, Is.EqualTo(CardRollMode.Single));
            Assert.That(C10004().Dice[0].Roll.Count, Is.EqualTo(1));
            Assert.That(default(CardRoll).Count, Is.EqualTo(1));
        }

        [Test]
        public void Reroll_ReappliesReservedModifiers()
        {
            // 1번이 2번에 +5를 예약, 2번은 눈이 7 미만이면 재굴림 1회: 새 눈에도 예약 +5가 다시 붙는다.
            var card = Normal("rr",
                A(1, F.Before(null, O.Add(CardTarget.Next, 5))),
                A(2, F.Before(C.Lt(V.Cur(Self), 7), O.Reroll(1))));
            var side = new TestSide(1, 1, 3);
            var result = Run(card, side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(1, 8)));
            Assert.That(result.Uses[1].FinalValue, Is.EqualTo(new BigInteger(8)));
        }

        [Test]
        public void ReservedModifiersApplyInTheOrderTheyWereQueued()
        {
            var addThenMul = Normal("a", A(1, F.Before(null, O.Add(CardTarget.Next, 1), O.Mul(CardTarget.Next, 2))), A(2));
            var mulThenAdd = Normal("b", A(1, F.Before(null, O.Mul(CardTarget.Next, 2), O.Add(CardTarget.Next, 1))), A(2));

            var sideA = new TestSide(1, 3);
            Run(addThenMul, sideA);
            Assert.That(sideA.DamageCalls.Last(), Is.EqualTo(new BigInteger(8)));

            var sideB = new TestSide(1, 3);
            Run(mulThenAdd, sideB);
            Assert.That(sideB.DamageCalls.Last(), Is.EqualTo(new BigInteger(7)));
        }

        [Test]
        public void SameDieEffectsSeeEarlierChangesAndConditionsUseTheCurrentEye()
        {
            // 눈 3 → +1 = 4 → 짝수라 ×2 = 8 → 8 이상이면 +10
            var card = Normal("chain", A(1,
                F.Before(null, O.Add(CardTarget.Self, 1)),
                F.Before(C.Even(V.Cur(Self)), O.Mul(CardTarget.Self, 2)),
                F.Before(C.Ge(V.Cur(Self), 8), O.Add(CardTarget.Self, 10))));
            var side = new TestSide(3);
            Assert.That(Run(card, side).DamageDealt, Is.EqualTo(new BigInteger(18)));
        }

        [Test]
        public void TargetsOutsideTheCardDiceCountAreIgnored()
        {
            var card = Normal("short",
                A(1, F.Before(null, O.Add(CardTarget.Die(4), 100), O.Add(CardTarget.NextTwo, 5), O.Add(CardTarget.Last, 1))),
                A(2));
            var side = new TestSide(1, 1);
            Run(card, side);
            Assert.That(side.DamageCalls, Is.EqualTo(Big(1, 7)), "다음 둘은 2번만, 마지막도 2번, 4번은 k 밖이라 무시");

            var single = Normal("one", A(1, F.Before(null, O.Add(CardTarget.Next, 9), O.Add(CardTarget.Last, 2))));
            var oneSide = new TestSide(1);
            Run(single, oneSide);
            Assert.That(oneSide.DamageCalls, Is.EqualTo(Big(3)), "마지막이 자신이면 즉시, 다음은 k 밖이라 무시");
        }

        [Test]
        public void EyesNeverGoBelowZeroAndZeroResultsStillRecordOneHit()
        {
            var card = Normal("floor",
                A(1, F.Before(null, O.Sub(CardTarget.Self, 100), O.Sub(CardTarget.Next, 50))),
                G(2),
                A(3, F.Before(null, O.Add(CardTarget.Self, V.Sub(V.Cur(Self), 10)))));
            var side = new TestSide(3, 2, 3);
            var result = Run(card, side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(0, 0)), "0 결과도 피해 1회");
            Assert.That(side.OwnBlock, Is.EqualTo(BigInteger.Zero), "방어도 +0");
            Assert.That(result.Uses[1].Amount, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.Uses[1].BlockGained, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void ManpowerZeroEndsTheCardAtOnce()
        {
            var card = Normal("lethal", A(1, F.After(null, O.ExtraDamage(5))), A(2), A(3));
            var side = new TestSide(6, 1, 1) { Manpower = 5 };
            var result = Run(card, side);

            Assert.That(result.StoppedEarly, Is.True);
            Assert.That(result.Uses.Count, Is.EqualTo(1));
            Assert.That(result.Events, Is.Empty, "죽은 뒤 after 효과는 하지 않는다");
            Assert.That(side.DamageCalls, Is.EqualTo(Big(6)));
            Assert.That(side.RemainingRolls, Is.EqualTo(2), "남은 주사위는 굴리지 않는다");

            var exact = Normal("single", A(1));
            var exactSide = new TestSide(6) { Manpower = 5 };
            Assert.That(Run(exact, exactSide).StoppedEarly, Is.False, "남은 단계가 없으면 일찍 끝난 것이 아니다");
        }

        [Test]
        public void ExtraDamageThatKillsStopsTheRestAndPendingReuseIsDropped()
        {
            var card = Normal("extra", A(1, F.After(null, O.ExtraDamage(10), O.Reuse(CardTarget.Self, 1, 1))), A(2));
            var side = new TestSide(1, 1) { Manpower = 5 };
            var result = Run(card, side);

            Assert.That(result.StoppedEarly, Is.True);
            Assert.That(side.DamageCalls, Is.EqualTo(Big(1, 10)));
            Assert.That(result.Uses.Count, Is.EqualTo(1));
            Assert.That(side.RemainingRolls, Is.EqualTo(1));

            var reuse = new TestSide(1, 1) { Manpower = 1 };
            var killed = Run(C10004(), reuse);
            Assert.That(killed.Uses.Count, Is.EqualTo(1), "결과가 죽이면 재사용도 없다");
            Assert.That(killed.StoppedEarly, Is.True);
        }

        [Test]
        public void ZeroManpowerCheckIsAboutTheOpponentNotTheEnemySideAccumulation()
        {
            // 적 편은 막힘 미정이라 도중 종료가 없다: 모든 주사위가 끝까지 돈다.
            var card = Normal("enemy", A(1, F.After(null, O.ExtraDamage(100))), A(2), A(3));
            var side = new TestSide(6, 6, 6) { Enemy = true, Manpower = 1 };
            var result = Run(card, side);

            Assert.That(result.StoppedEarly, Is.False);
            Assert.That(result.Uses.Count, Is.EqualTo(3));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(118)));
            Assert.That(result.BlockKnown, Is.False);
            Assert.That(result.Unblocked, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void FirstUseOnlyEffectsAreSkippedOnReuse()
        {
            var card = Normal("first", A(1,
                FirstUseBefore(null, O.Add(CardTarget.Self, 10)),
                F.After(null, O.Reuse(CardTarget.Self, 1, 1))));
            var side = new TestSide(1, 1);
            var result = Run(card, side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(11, 1)));
            Assert.That(result.Uses.Select(use => use.Pass), Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void ReuseOnTheLastDieRunsOnlyAfterThatDiesFirstUse()
        {
            // 41401: 1·2번이 1 이하면 마지막 +3, 3번이 0이면 마지막 재사용(최대 1회).
            var side = new TestSide(1, 1, 0, 2, 6);
            var result = Run(C41401(), side);

            Assert.That(result.Uses.Select(use => (use.DieNumber, use.Pass)),
                Is.EqualTo(new[] { (1, 0), (2, 0), (3, 0), (4, 0), (4, 1) }), "3번은 재사용하지 않고 4번의 첫 사용 뒤에 4번을 재사용");
            Assert.That(side.DamageCalls, Is.EqualTo(Big(8, 12)), "예약 보정(+3 +3)은 재사용에도 다시 적용된다");
            Assert.That(side.RemainingRolls, Is.EqualTo(0));

            var none = new TestSide(5, 5, 4, 2);
            Run(C41401(), none);
            Assert.That(none.DamageCalls, Is.EqualTo(Big(2)), "3번 눈이 0이 아니면 재사용 없음");
        }

        [Test]
        public void ReuseCountIsCappedByTheMaximumPerDie()
        {
            var card = Normal("cap", A(1, F.After(null, O.Reuse(CardTarget.Self, 5, 3))));
            var side = new TestSide(1, 1, 1, 1, 1);
            var result = Run(card, side);

            Assert.That(result.Uses.Count, Is.EqualTo(4), "첫 사용 + 최대 3회 재사용");
            Assert.That(side.RemainingRolls, Is.EqualTo(1));
        }

        [Test]
        public void SpendBlockCountsTheBlockFromBeforeTheCard()
        {
            var side = new TestSide(2, 3, 4) { OwnBlock = 20 };
            var result = Run(C30602(), side);

            // 카드 전 방어도 20 + 1·2번 5 = 25, 3번이 12를 빼서 눈에 더한다: 4 + 12 = 16.
            Assert.That(side.DamageCalls, Is.EqualTo(Big(16)));
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(13)));
            var spend = result.Events.Single();
            Assert.That(spend.Kind, Is.EqualTo(CardEventKind.SpendBlock));
            Assert.That(spend.Amount, Is.EqualTo(new BigInteger(12)));
            Assert.That(result.BlockLost, Is.EqualTo(new BigInteger(12)));

            var small = new TestSide(1, 1, 4);
            Run(C30602(), small);
            Assert.That(small.DamageCalls, Is.EqualTo(Big(6)), "방어도가 12보다 적으면 있는 만큼만");
            Assert.That(small.OwnBlock, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void ExtraDamageFromCurrentBlockIncludesTheBlockFromBeforeTheCard()
        {
            var side = new TestSide(2, 4) { OwnBlock = 5 };
            var result = Run(C20206(), side);

            // 방어도 5 + 8 = 13 → 추가 피해 13, 절반 올림 7.
            Assert.That(side.DamageCalls, Is.EqualTo(Big(4, 13)));
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(7)));
            Assert.That(result.NetBlock, Is.EqualTo(new BigInteger(2)));
        }

        [Test]
        public void EnemySideRejectsCardsThatReadBlockedOrUnblockedDamage()
        {
            Assert.That(C30005().ReadsDamageOutcome, Is.True);
            Assert.That(C30105().ReadsDamageOutcome, Is.True);
            Assert.That(C20206().ReadsDamageOutcome, Is.False);
            Assert.That(C40004().ReadsDamageOutcome, Is.False);

            var enemy = new TestSide(1, 1, 6) { Enemy = true };
            Assert.Throws<InvalidOperationException>(() => Run(C30005(), enemy));
            var enemyBlocked = new TestSide(3, 3, 2) { Enemy = true };
            Assert.Throws<InvalidOperationException>(() => Run(C30105(), enemyBlocked));
        }

        [Test]
        public void PlayerSide_30005_And_30105_ReadTheirBlockedAndUnblockedDamage()
        {
            var side = new TestSide(1, 1, 6) { OpponentBlock = 4 };
            Run(C30005(), side);
            // 4 → 1·1이 2 막음 → 3번 6 중 2 막힘, 4 안 막힘 → 추가 방어도 4.
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(4)));

            var blocked = new TestSide(3, 3, 2) { OpponentBlock = 4 };
            Run(C30105(), blocked);
            // 막힌 양 3 + 1 = 4 → 수 주사위 눈 2 + 4 = 6.
            Assert.That(blocked.OwnBlock, Is.EqualTo(new BigInteger(6)));
        }

        [Test]
        public void EnemySideUsesTheSameEvaluatorAndKeepsRerollAndReuse()
        {
            var side = new TestSide(2, 4) { Enemy = true };
            var result = Run(C20206(), side);
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(12)), "적의 타격 합");
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.BlockKnown, Is.False);

            var reroll = new TestSide(0, 5) { Enemy = true };
            Assert.That(Run(C10003(), reroll).DamageDealt, Is.EqualTo(new BigInteger(5)));
            var reuse = new TestSide(1, 1, 3) { Enemy = true };
            Assert.That(Run(C10004(), reuse).DamageDealt, Is.EqualTo(new BigInteger(5)));
        }

        [Test]
        public void BasicCardsGetTheBossBonusOnTheirResult()
        {
            var attack = new TestSide(3) { AttackBonus = 2, GuardBonus = 4 };
            Assert.That(Run(C10000(), attack).DamageDealt, Is.EqualTo(new BigInteger(5)));
            var guard = new TestSide(3) { AttackBonus = 2, GuardBonus = 4 };
            Run(C10100(), guard);
            Assert.That(guard.OwnBlock, Is.EqualTo(new BigInteger(7)));

            var shop = new TestSide(3) { AttackBonus = 2 };
            Assert.That(Run(Normal("10001", A(1)), shop).DamageDealt, Is.EqualTo(new BigInteger(3)), "상점 카드는 강화 없음");
        }

        [Test]
        public void RandomDamageUsesTheSideRandomAndZeroResultIsStillAHit()
        {
            var side = new TestSide(6).WithRandoms(17);
            var result = Run(C10009(), side);

            Assert.That(side.DamageCalls, Is.EqualTo(Big(0, 17)));
            Assert.That(result.DamageDealt, Is.EqualTo(new BigInteger(17)));
            Assert.That(result.Events.Single().Kind, Is.EqualTo(CardEventKind.RandomDamage));
        }

        [Test]
        public void ElseBranchRunsWhenTheConditionFails()
        {
            var odd = new TestSide(3);
            Assert.That(Run(C10007(), odd).DamageDealt, Is.EqualTo(new BigInteger(9)));
            Assert.That(odd.OwnBlock, Is.EqualTo(BigInteger.Zero));

            var even = new TestSide(4);
            Assert.That(Run(C10007(), even).DamageDealt, Is.EqualTo(new BigInteger(4)));
            Assert.That(even.OwnBlock, Is.EqualTo(new BigInteger(4)), "짝수면 원래 눈만큼 추가 방어도");
        }

        [Test]
        public void MaxOfAndMinOfRollThatManyTimesAndKeepTheChosenValue()
        {
            var two = new TestSide(2, 5);
            var result = Run(C10105(), two);
            Assert.That(two.OwnBlock, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.Uses[0].Rolls, Is.EqualTo(Big(2, 5)));
            Assert.That(result.Uses[0].RawValue, Is.EqualTo(new BigInteger(5)));

            var three = new TestSide(1, 1, 1, 6, 3, 4);
            Run(C40102(), three);
            Assert.That(three.OwnBlock, Is.EqualTo(new BigInteger(3 + 12)), "세 번 굴려 가장 작은 값 + 12");
            Assert.That(three.RemainingRolls, Is.EqualTo(0));
        }

        [Test]
        public void FaceConditionsReadTheDiceFaceList()
        {
            // 면이 모두 같은 주사위에서는 distinct 거짓, same 참, 구성 {1..6} 거짓.
            var card = Normal("faces", A(1,
                F.Before(C.Faces(Self, CardFaceTest.Distinct), O.Add(CardTarget.Self, 100)),
                F.Before(C.Faces(Self, CardFaceTest.Same), O.Add(CardTarget.Self, 10)),
                F.Before(C.Faces(Self, CardFaceTest.Set, new[] { 1, 2, 3, 4, 5, 6 }), O.Add(CardTarget.Self, 1000)),
                F.Before(C.AllFaces(CardFaceTest.Same), O.Add(CardTarget.Self, 1))));
            var side = new TestSide(0).WithFaces(1, 3, 3, 3, 3, 3, 3);
            Assert.That(Run(card, side).DamageDealt, Is.EqualTo(new BigInteger(11)));

            var normal = new TestSide(0);
            Assert.That(Run(card, normal).DamageDealt, Is.EqualTo(new BigInteger(1100)));
        }

        [Test]
        public void FaceValuesAreTheFaceListMaxMinAndSpread()
        {
            var card = Normal("faceValues", A(1, F.Before(null,
                O.Add(CardTarget.Self, V.Add(V.FaceMax(Self), V.Mul(100, V.FaceMin(Self)), V.Mul(1000, V.FaceSpread(Self)))))));
            var side = new TestSide(0).WithFaces(1, 2, 2, 7, 7, 9, 9);
            Assert.That(Run(card, side).DamageDealt, Is.EqualTo(new BigInteger(9 + 200 + 7000)));
        }

        [Test]
        public void ArithmeticValuesWork_Half_Mul_Sub_CountCur()
        {
            var side = new TestSide(1, 1, 1);
            Run(C30102(), side);
            Assert.That(side.OwnBlock, Is.EqualTo(new BigInteger(1 + 18)), "1인 눈 하나당 +6");

            var half = new TestSide(5, 4);
            var result = Run(C20301(), half);
            Assert.That(result.Events.Select(e => e.Amount), Is.EqualTo(Big(3, 2)), "눈의 절반 올림");
            Assert.That(half.DamageCalls, Is.EqualTo(Big(3, 2)));
        }

        [Test]
        public void MinCurAndDistinctValuesAndCountBelowSelf()
        {
            var side = new TestSide(5, 2, 6, 1);
            Run(C41201(), side);
            Assert.That(side.DamageCalls, Is.EqualTo(Big(6, 1 + 2)), "앞 세 눈 중 가장 작은 값만큼 증가");
        }

        [Test]
        public void ComparisonsAndGroupConditions()
        {
            // 차이 조건을 먼저(눈 4, 앞 3 → 차 1 ≤ 2 → +500), 그다음 묶음 조건(504 > 3, 6 아님, 앞이 홀수 → +50).
            var card = Normal("cmp", A(1), A(2,
                F.Before(C.Le(V.AbsDiff(V.Cur(Self), V.Cur(Prev)), 2), O.Add(CardTarget.Self, 500)),
                F.Before(C.All(C.Gt(V.Cur(Self), V.Cur(Prev)), C.Not(C.Eq(V.Cur(Self), 6)), C.Any(C.Odd(V.Cur(Prev)), C.MulOf(V.Cur(Self), 4))),
                    O.Add(CardTarget.Self, 50))));
            var side = new TestSide(3, 4);
            Run(card, side);
            Assert.That(side.DamageCalls.Last(), Is.EqualTo(new BigInteger(4 + 50 + 500)));
        }

        // ---- 검증 ----

        [Test]
        public void MalformedCardsAreRejectedWhenBuilt()
        {
            // 아직 굴리지 않은 주사위의 눈은 참조할 수 없다.
            Assert.Throws<ArgumentException>(() => Normal("bad1", A(1, F.Before(C.Eq(V.Cur(CardDieRef.Die(2)), 1), O.Add(CardTarget.Self, 1))), A(2)));
            // 1번 주사위에는 바로 앞이 없다.
            Assert.Throws<ArgumentException>(() => Normal("bad2", A(1, F.Before(C.Eq(V.Cur(Prev), 1), O.Add(CardTarget.Self, 1)))));
            // 재굴림은 before 전용.
            Assert.Throws<ArgumentException>(() => Normal("bad3", A(1, F.After(null, O.Reroll(1)))));
            // 이미 처리한 주사위는 바꿀 수 없다.
            Assert.Throws<ArgumentException>(() => Normal("bad4", A(1), A(2, F.Before(null, O.Add(CardTarget.Die(1), 1)))));
            // 재사용 대상은 자신 또는 마지막만.
            Assert.Throws<ArgumentException>(() => Normal("bad5", A(1, F.After(null, O.Reuse(CardTarget.Next, 1, 1))), A(2)));
            // 주사위는 1~4개, 번호는 1부터 차례로.
            Assert.Throws<ArgumentException>(() => Normal("bad6"));
            Assert.Throws<ArgumentException>(() => Normal("bad7", A(2)));
            Assert.Throws<ArgumentException>(() => new CardDefinition("", CardTier.Normal, 3, 6, true, new[] { A(1) }));
        }

        [Test]
        public void CardModelCarriesTierCostPriceAndRemovable()
        {
            var basic = C10000();
            Assert.That(basic.IsBasic, Is.True);
            Assert.That(basic.Price, Is.Null);
            Assert.That(basic.Removable, Is.False);
            Assert.That(basic.Name, Is.EqualTo("10000"));
            var strong = new CardDefinition("20105", CardTier.Strong, 4, 10, true, new[] { G(1), A(2) });
            Assert.That(strong.DiceCount, Is.EqualTo(2));
            Assert.That(strong.Dice.Select(die => die.Kind), Is.EqualTo(new[] { CardDieKind.Guard, CardDieKind.Attack }));
            Assert.That(strong.Dice[0].Roll.Mode, Is.EqualTo(CardRollMode.Single));
        }
    }
}
