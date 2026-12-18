using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using C = Game.Core.Combat.CardCondition;
using F = Game.Core.Combat.CardEffect;
using O = Game.Core.Combat.CardOp;
using V = Game.Core.Combat.CardValue;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 카드 평가기 단위 테스트용 편(<see cref="ICardSide"/>). 굴림은 지정한 순서대로 나오고(남으면·모자라면 테스트가 잡는다),
    /// 면은 기본 1~6이며 주사위마다 바꿀 수 있다. 플레이어 편은 상대 방어도 → 인력 순으로 깎고, 적 편(<see cref="Enemy"/>)은 막힘 미정이다.
    /// </summary>
    internal sealed class TestSide : ICardSide
    {
        private readonly Queue<int> rolls = new Queue<int>();
        private readonly Queue<int> randoms = new Queue<int>();
        private readonly Random sampler;
        private readonly Dictionary<int, int[]> faces = new Dictionary<int, int[]>();

        public BigInteger OwnBlock { get; set; }
        public BigInteger OpponentBlock { get; set; }
        public BigInteger Manpower { get; set; } = BigInteger.Pow(10, 30);
        public bool Enemy { get; set; }
        public int AttackBonus { get; set; }
        public int GuardBonus { get; set; }
        public int RollsTaken { get; private set; }
        public List<BigInteger> DamageCalls { get; } = new List<BigInteger>();

        public TestSide(params int[] fixedRolls)
        {
            foreach (int roll in fixedRolls)
                rolls.Enqueue(roll);
        }

        /// <summary>표본 추출용: 굴림·무작위를 난수로 뽑는다(면 1~6).</summary>
        public TestSide(Random sampler)
        {
            this.sampler = sampler;
        }

        public int RemainingRolls => rolls.Count;

        public TestSide WithRandoms(params int[] values)
        {
            foreach (int value in values)
                randoms.Enqueue(value);
            return this;
        }

        public TestSide WithFaces(int die, params int[] values)
        {
            faces[die] = values;
            return this;
        }

        public BigInteger Roll(int die)
        {
            RollsTaken++;
            if (sampler != null)
                return sampler.Next(1, 7);
            if (rolls.Count == 0)
                throw new InvalidOperationException("The test side ran out of scripted rolls.");
            return rolls.Dequeue();
        }

        public IReadOnlyList<BigInteger> Faces(int die) =>
            (faces.TryGetValue(die, out var custom) ? custom : new[] { 1, 2, 3, 4, 5, 6 }).Select(face => (BigInteger)face).ToList();

        public int RandomInclusive(int min, int max)
        {
            if (sampler != null)
                return sampler.Next(min, max + 1);
            if (randoms.Count == 0)
                throw new InvalidOperationException("The test side ran out of scripted random values.");
            int value = randoms.Dequeue();
            if (value < min || value > max)
                throw new InvalidOperationException("The scripted random value is outside the requested range.");
            return value;
        }

        public CardDamageOutcome Damage(BigInteger amount)
        {
            DamageCalls.Add(amount);
            if (Enemy)
                return CardDamageOutcome.Pending;

            BigInteger blocked = BigInteger.Min(OpponentBlock, amount);
            OpponentBlock -= blocked;
            BigInteger unblocked = amount - blocked;
            Manpower -= unblocked;
            return new CardDamageOutcome(blocked, unblocked, Manpower > 0);
        }

        public BigInteger BasicBonus(CardDieKind kind) => kind == CardDieKind.Attack ? AttackBonus : GuardBonus;
    }

    /// <summary>테스트용 카드 제작 약어와 CARD_SET_1 6절 대표 카드.</summary>
    internal static class TestCards
    {
        public static readonly CardDieRef Self = CardDieRef.Self;
        public static readonly CardDieRef Prev = CardDieRef.Prev;

        public static CardDefinition Normal(string id, params CardDie[] dice) =>
            new CardDefinition(id, CardTier.Normal, 3, 6, true, dice);

        public static CardDie A(int number, params CardEffect[] effects) =>
            new CardDie(number, CardDieKind.Attack, default, effects);

        public static CardDie G(int number, params CardEffect[] effects) =>
            new CardDie(number, CardDieKind.Guard, default, effects);

        public static CardDie A(int number, CardRoll roll, params CardEffect[] effects) =>
            new CardDie(number, CardDieKind.Attack, roll, effects);

        public static CardDie G(int number, CardRoll roll, params CardEffect[] effects) =>
            new CardDie(number, CardDieKind.Guard, roll, effects);

        /// <summary>최초 사용 때만(재사용 중에는 판정하지 않는) after 효과.</summary>
        public static CardEffect FirstUseAfter(CardCondition condition, params CardOp[] ops) =>
            new CardEffect(CardPhase.After, condition, ops, null, true);

        public static CardEffect FirstUseBefore(CardCondition condition, params CardOp[] ops) =>
            new CardEffect(CardPhase.Before, condition, ops, null, true);

        // ---- 6-7 고정 굴림 사례의 카드 ----

        public static CardDefinition C10004() =>
            Normal("10004", A(1, F.After(C.Eq(V.Cur(Self), 1), O.Reuse(CardTarget.Self, 1, 2))));

        public static CardDefinition C20007() =>
            Normal("20007",
                A(1, F.Before(C.Eq(V.Cur(Self), V.FaceMin(Self)), O.Add(CardTarget.Next, 10))),
                A(2, F.After(C.Eq(V.Orig(Self), V.FaceMax(Self)), O.Reuse(CardTarget.Self, 1, 1))));

        public static CardDefinition C20206() =>
            Normal("20206",
                G(1, F.Before(C.Even(V.Cur(Self)), O.Add(CardTarget.Self, 6))),
                A(2, F.After(C.Even(V.Cur(Self)), O.ExtraDamage(V.Block(CardBlockSide.Own)), O.HalveBlock(CardRound.Ceil))));

        public static CardDefinition C30601() =>
            Normal("30601", G(1), G(2),
                A(3, FirstUseAfter(null, O.Reuse(CardTarget.Self, V.CountBelowSelf(), 2))));

        public static CardDefinition C30607() =>
            Normal("30607",
                G(1, F.Before(C.Not(C.Faces(Self, CardFaceTest.Distinct)), O.Half(CardTarget.Last, CardRound.Floor))),
                G(2, F.Before(C.Not(C.Faces(Self, CardFaceTest.Same)), O.Half(CardTarget.Last, CardRound.Floor))),
                A(3, F.Before(null, O.Mul(CardTarget.Self, 4))));

        public static CardDefinition C40004() =>
            Normal("40004",
                A(1, F.Before(null, O.Set(CardTarget.Self, 0))),
                A(2, F.Before(null, O.Set(CardTarget.Self, 0))),
                A(3, F.Before(null, O.Set(CardTarget.Self, 0))),
                A(4, F.After(C.Ge(V.LostSum(1, 2, 3), 18), O.Reuse(CardTarget.Self, 2, 2))));

        public static CardDefinition C40801() =>
            Normal("40801",
                G(1),
                A(2, F.Before(C.Eq(V.Orig(Self), V.Orig(1)), O.Set(CardTarget.Self, 0))),
                A(3, F.Before(C.Eq(V.Orig(Self), V.Orig(2)), O.Set(CardTarget.Self, 0))),
                A(4, F.After(C.DistinctValues(V.Orig(1), V.Orig(2), V.Orig(3), V.Orig(4)), O.Reuse(CardTarget.Self, 1, 1))));

        // ---- 그 밖의 대표 카드 ----

        public static CardDefinition C10000() =>
            new CardDefinition("10000", CardTier.Basic, 3, null, false, new[] { A(1) });

        public static CardDefinition C10100() =>
            new CardDefinition("10100", CardTier.Basic, 3, null, false, new[] { G(1) });

        public static CardDefinition C10002() =>
            Normal("10002", A(1, F.Before(C.Le(V.Cur(Self), 6), O.Mul(CardTarget.Self, 3))));

        public static CardDefinition C10003() =>
            Normal("10003", A(1, F.Before(C.Eq(V.Cur(Self), 0), O.Reroll(2))));

        public static CardDefinition C10007() =>
            Normal("10007",
                A(1, new CardEffect(CardPhase.Before, C.Odd(V.Cur(Self)), new[] { O.Add(CardTarget.Self, 6) },
                    new[] { O.ExtraBlock(V.Orig(Self)) })));

        public static CardDefinition C10009() =>
            Normal("10009",
                A(1, F.Before(null, O.Set(CardTarget.Self, 0)), F.After(null, O.RandomDamage(0, 30))));

        public static CardDefinition C10102() =>
            Normal("10102", G(1, F.After(C.Ne(V.Cur(Self), V.FaceMax(Self)), O.Reuse(CardTarget.Self, 1, 1))));

        public static CardDefinition C10105() =>
            Normal("10105", G(1, CardRoll.MaxOf(2)));

        public static CardDefinition C30005() =>
            Normal("30005", A(1), A(2), A(3, F.After(null, O.ExtraBlock(V.UnblockedThisDie()))));

        public static CardDefinition C30105() =>
            Normal("30105", A(1), A(2), G(3, F.Before(null, O.Add(CardTarget.Self, V.BlockedThisCard()))));

        public static CardDefinition C30102() =>
            Normal("30102", A(1), A(2),
                G(3, F.Before(null,
                    O.Add(CardTarget.Self, V.Mul(6, V.CountCur(new[] { 1, 2, 3 }, 1))))));

        public static CardDefinition C30602() =>
            Normal("30602", G(1), G(2), A(3, F.Before(null, O.SpendBlock(12, CardTarget.Self))));

        public static CardDefinition C40102() =>
            Normal("40102", A(1), A(2), A(3), G(4, CardRoll.MinOf(3), F.Before(null, O.Add(CardTarget.Self, 12))));

        public static CardDefinition C41401() =>
            Normal("41401",
                G(1, F.Before(C.Le(V.Cur(Self), 1), O.Add(CardTarget.Last, 3))),
                G(2, F.Before(C.Le(V.Cur(Self), 1), O.Add(CardTarget.Last, 3))),
                G(3, F.Before(C.Eq(V.Cur(Self), 0), O.Reuse(CardTarget.Last, 1, 1))),
                A(4));

        public static CardDefinition C20301() =>
            Normal("20301",
                G(1, F.After(null, O.ExtraDamage(V.Half(V.Cur(Self), CardRound.Ceil)))),
                G(2, F.After(null, O.ExtraDamage(V.Half(V.Cur(Self), CardRound.Ceil)))));

        public static CardDefinition C41201() =>
            Normal("41201", G(1), G(2), A(3), A(4, F.Before(null, O.Add(CardTarget.Self, V.MinCur(1, 2, 3)))));

        public static CardDefinition C41402() =>
            Normal("41402",
                G(1, F.Before(C.Eq(V.Cur(Self), 1), O.Add(CardTarget.Last, 4))),
                G(2, F.Before(C.Eq(V.Cur(Self), 1), O.Add(CardTarget.Last, 4))),
                G(3, F.Before(C.Eq(V.Cur(Self), 1), O.Add(CardTarget.Last, 4))),
                A(4));
    }
}
