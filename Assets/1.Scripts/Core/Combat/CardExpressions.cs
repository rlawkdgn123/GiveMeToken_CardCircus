using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>올림·버림(CARD_SET_1 6-6 <c>round</c>).</summary>
    public enum CardRound
    {
        Floor,
        Ceil
    }

    public enum CardBlockSide
    {
        Own,
        Opponent
    }

    public enum CardDieRefKind
    {
        Self,
        Prev,
        Number
    }

    /// <summary>값 참조·조건에서 주사위를 가리키는 법(6-4 <c>d</c>): 자신, 바로 앞, 번호(1부터).</summary>
    public readonly struct CardDieRef : IEquatable<CardDieRef>
    {
        public CardDieRefKind Kind { get; }

        /// <summary>Kind가 Number일 때 주사위 번호(1~4).</summary>
        public int Number { get; }

        private CardDieRef(CardDieRefKind kind, int number)
        {
            Kind = kind;
            Number = number;
        }

        public static CardDieRef Self => default;
        public static CardDieRef Prev => new CardDieRef(CardDieRefKind.Prev, 0);

        public static CardDieRef Die(int number)
        {
            if (number < 1 || number > CardEvaluator.DiceCount)
                throw new ArgumentOutOfRangeException(nameof(number));
            return new CardDieRef(CardDieRefKind.Number, number);
        }

        public static implicit operator CardDieRef(int number) => Die(number);

        /// <summary>출처 주사위 번호(1부터)에서 이 참조가 가리키는 번호(1부터). 바로 앞인데 1번이면 0을 돌려준다(검증이 거른다).</summary>
        public int ResolveNumber(int sourceNumber)
        {
            switch (Kind)
            {
                case CardDieRefKind.Self: return sourceNumber;
                case CardDieRefKind.Prev: return sourceNumber - 1;
                default: return Number;
            }
        }

        public bool Equals(CardDieRef other) => Kind == other.Kind && Number == other.Number;
        public override bool Equals(object obj) => obj is CardDieRef other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ Number;
        public override string ToString() => Kind == CardDieRefKind.Number ? Number.ToString() : Kind.ToString().ToLowerInvariant();
    }

    public enum CardTargetKind
    {
        Self,
        Next,
        NextTwo,
        Last,
        Die
    }

    /// <summary>
    /// 눈을 바꾸는 효과의 대상(6-6): 자신, 다음, 다음 둘, 마지막(k번), 번호. 자신이 아닌 대상은 예약 보정이 되고,
    /// 카드의 주사위 수 k 밖은 무시한다(1절). 번호 대상은 출처 주사위 번호 이상이어야 한다(이미 처리한 주사위는 못 바꾼다).
    /// </summary>
    public readonly struct CardTarget : IEquatable<CardTarget>
    {
        public CardTargetKind Kind { get; }

        /// <summary>Kind가 Die일 때 주사위 번호(1~4).</summary>
        public int Number { get; }

        private CardTarget(CardTargetKind kind, int number)
        {
            Kind = kind;
            Number = number;
        }

        public static CardTarget Self => default;
        public static CardTarget Next => new CardTarget(CardTargetKind.Next, 0);
        public static CardTarget NextTwo => new CardTarget(CardTargetKind.NextTwo, 0);
        public static CardTarget Last => new CardTarget(CardTargetKind.Last, 0);

        public static CardTarget Die(int number)
        {
            if (number < 1 || number > CardEvaluator.DiceCount)
                throw new ArgumentOutOfRangeException(nameof(number));
            return new CardTarget(CardTargetKind.Die, number);
        }

        public static implicit operator CardTarget(int number) => Die(number);

        /// <summary>출처 주사위(0부터)와 카드의 주사위 수 k에서 이 대상이 가리키는 주사위 위치(0부터, k 밖 제외).</summary>
        public IReadOnlyList<int> Resolve(int sourceIndex, int diceCount)
        {
            var result = new List<int>(2);
            switch (Kind)
            {
                case CardTargetKind.Self: result.Add(sourceIndex); break;
                case CardTargetKind.Next: result.Add(sourceIndex + 1); break;
                case CardTargetKind.NextTwo: result.Add(sourceIndex + 1); result.Add(sourceIndex + 2); break;
                case CardTargetKind.Last: result.Add(diceCount - 1); break;
                default: result.Add(Number - 1); break;
            }

            result.RemoveAll(index => index < 0 || index >= diceCount);
            return result;
        }

        public bool Equals(CardTarget other) => Kind == other.Kind && Number == other.Number;
        public override bool Equals(object obj) => obj is CardTarget other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ Number;
        public override string ToString() => Kind == CardTargetKind.Die ? Number.ToString() : Kind.ToString().ToLowerInvariant();
    }

    public enum CardValueKind
    {
        /// <summary>상수.</summary>
        Const,
        /// <summary>지금 눈(<c>cur</c>).</summary>
        Cur,
        /// <summary>원래 눈(<c>orig</c>, 굴려서 고른 값·재굴림 뒤면 새 값).</summary>
        Orig,
        FaceMax,
        FaceMin,
        FaceSpread,
        MinCur,
        SumOrig,
        CountCur,
        CountBelowSelf,
        AbsDiff,
        Block,
        LostSum,
        BlockedThisCard,
        UnblockedThisDie,
        /// <summary>합(SPEC 5절 <c>add</c>): 피연산자 둘 이상.</summary>
        Add,
        /// <summary>차(SPEC 5절 <c>sub</c>, 음수 가능): Left − Right.</summary>
        Sub,
        /// <summary>곱(SPEC 5절 <c>mul</c>): 피연산자 둘 이상.</summary>
        Mul,
        /// <summary>절반(SPEC 5절 <c>half</c>): Left의 절반, 올림·버림.</summary>
        Half
    }

    /// <summary>값 참조(6-4). 효과가 실행되는 그 시점의 값으로 계산한다. 불변이고 팩터리로만 만든다.</summary>
    public sealed class CardValue
    {
        public CardValueKind Kind { get; }
        public BigInteger Number { get; }
        public CardDieRef Die { get; }
        public IReadOnlyList<int> Dice { get; }
        public CardValue Left { get; }
        public CardValue Right { get; }

        /// <summary>Add·Mul의 피연산자.</summary>
        public IReadOnlyList<CardValue> Operands { get; }

        public CardBlockSide Side { get; }
        public CardRound Round { get; }

        private CardValue(CardValueKind kind, BigInteger number = default, CardDieRef die = default,
            IReadOnlyList<int> dice = null, CardValue left = null, CardValue right = null,
            CardBlockSide side = CardBlockSide.Own, CardRound round = CardRound.Floor,
            IReadOnlyList<CardValue> operands = null)
        {
            Kind = kind;
            Number = number;
            Die = die;
            Dice = dice ?? Array.Empty<int>();
            Left = left;
            Right = right;
            Operands = operands ?? Array.Empty<CardValue>();
            Side = side;
            Round = round;
        }

        private static IReadOnlyList<int> Dice4(IEnumerable<int> dice)
        {
            var list = (dice ?? throw new ArgumentNullException(nameof(dice))).ToArray();
            if (list.Length == 0 || list.Any(die => die < 1 || die > CardEvaluator.DiceCount))
                throw new ArgumentException("A dice list needs dice numbers 1 to 4.", nameof(dice));
            return Array.AsReadOnly(list);
        }

        public static CardValue Const(BigInteger value)
        {
            if (value.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "A card constant cannot be negative.");
            return new CardValue(CardValueKind.Const, value);
        }

        public static implicit operator CardValue(int value) => Const(value);

        public static CardValue Cur(CardDieRef die) => new CardValue(CardValueKind.Cur, die: die);
        public static CardValue Orig(CardDieRef die) => new CardValue(CardValueKind.Orig, die: die);
        public static CardValue FaceMax(CardDieRef die) => new CardValue(CardValueKind.FaceMax, die: die);
        public static CardValue FaceMin(CardDieRef die) => new CardValue(CardValueKind.FaceMin, die: die);
        public static CardValue FaceSpread(CardDieRef die) => new CardValue(CardValueKind.FaceSpread, die: die);
        public static CardValue MinCur(params int[] dice) => new CardValue(CardValueKind.MinCur, dice: Dice4(dice));
        public static CardValue SumOrig(params int[] dice) => new CardValue(CardValueKind.SumOrig, dice: Dice4(dice));

        /// <summary>지금 눈이 <paramref name="equalTo"/>인 주사위의 개수.</summary>
        public static CardValue CountCur(IEnumerable<int> dice, BigInteger equalTo) =>
            new CardValue(CardValueKind.CountCur, equalTo, dice: Dice4(dice));

        /// <summary>앞 주사위 중 지금 눈이 자신보다 작은 개수.</summary>
        public static CardValue CountBelowSelf() => new CardValue(CardValueKind.CountBelowSelf);

        public static CardValue AbsDiff(CardValue left, CardValue right) =>
            new CardValue(CardValueKind.AbsDiff, left: left ?? throw new ArgumentNullException(nameof(left)),
                right: right ?? throw new ArgumentNullException(nameof(right)));

        public static CardValue Block(CardBlockSide side) => new CardValue(CardValueKind.Block, side: side);

        /// <summary>그 주사위들이 <c>set</c>으로 잃은 눈의 합(바뀌기 직전 값 − 바뀐 값, 늘어난 경우는 0).</summary>
        public static CardValue LostSum(params int[] dice) => new CardValue(CardValueKind.LostSum, dice: Dice4(dice));

        /// <summary>이 카드가 지금까지 준 피해 중 막힌 양. 적 편에서는 쓸 수 없다.</summary>
        public static CardValue BlockedThisCard() => new CardValue(CardValueKind.BlockedThisCard);

        /// <summary>이 주사위의 결과 피해 중 막히지 않은 양. 적 편에서는 쓸 수 없다.</summary>
        public static CardValue UnblockedThisDie() => new CardValue(CardValueKind.UnblockedThisDie);

        private static IReadOnlyList<CardValue> Operands2(CardValue[] values)
        {
            if (values == null || values.Length < 2 || values.Any(value => value == null))
                throw new ArgumentException("A sum or product needs at least two values.", nameof(values));
            return Array.AsReadOnly((CardValue[])values.Clone());
        }

        /// <summary>합(SPEC 5절 <c>add</c>).</summary>
        public static CardValue Add(params CardValue[] values) => new CardValue(CardValueKind.Add, operands: Operands2(values));

        /// <summary>차 left − right(SPEC 5절 <c>sub</c>, 음수 가능. 눈에 적용할 때 0 미만은 0).</summary>
        public static CardValue Sub(CardValue left, CardValue right) =>
            new CardValue(CardValueKind.Sub, left: left ?? throw new ArgumentNullException(nameof(left)),
                right: right ?? throw new ArgumentNullException(nameof(right)));

        /// <summary>곱(SPEC 5절 <c>mul</c>).</summary>
        public static CardValue Mul(params CardValue[] values) => new CardValue(CardValueKind.Mul, operands: Operands2(values));

        /// <summary>절반(SPEC 5절 <c>half</c>, 올림·버림).</summary>
        public static CardValue Half(CardValue value, CardRound round) =>
            new CardValue(CardValueKind.Half, left: value ?? throw new ArgumentNullException(nameof(value)), round: round);

        /// <summary>이 값이 이 카드 쪽 막힘 결과(막힌 양·막히지 않은 양)를 읽는가.</summary>
        internal bool ReadsDamageOutcome =>
            Kind == CardValueKind.BlockedThisCard || Kind == CardValueKind.UnblockedThisDie ||
            (Left?.ReadsDamageOutcome ?? false) || (Right?.ReadsDamageOutcome ?? false) ||
            Operands.Any(operand => operand.ReadsDamageOutcome);
    }

    public enum CardConditionKind
    {
        Eq,
        Ne,
        Ge,
        Le,
        Gt,
        Lt,
        Odd,
        Even,
        MulOf,
        Faces,
        All,
        Any,
        Not,
        /// <summary>굴린 눈 비교: 나열한 값이 모두 서로 다르다(40801). 면 목록 조건(<see cref="Faces"/>)과 다르다.</summary>
        DistinctValues
    }

    public enum CardFaceTest
    {
        /// <summary>면이 모두 서로 다르다.</summary>
        Distinct,
        /// <summary>면이 모두 같다.</summary>
        Same,
        /// <summary>면 구성이 정확히 주어진 집합이다(중복 포함 같은 목록).</summary>
        Set
    }

    /// <summary>조건(6-5). 불변, 팩터리로만 만든다. 없음(null)은 「늘 실행」이다.</summary>
    public sealed class CardCondition
    {
        public CardConditionKind Kind { get; }
        public CardValue Left { get; }
        public CardValue Right { get; }

        /// <summary>MulOf의 n.</summary>
        public int Multiple { get; }

        /// <summary>Faces 조건의 주사위. AllDice가 참이면 쓰지 않는다.</summary>
        public CardDieRef FaceDie { get; }

        /// <summary>Faces 조건이 카드의 모든 주사위(1~k)에 대한 것인가(6-5 <c>die: "all"</c>).</summary>
        public bool AllDice { get; }

        public CardFaceTest FaceTest { get; }
        public IReadOnlyList<int> FaceSet { get; }
        public IReadOnlyList<CardCondition> Children { get; }
        public IReadOnlyList<CardValue> Values { get; }

        private CardCondition(CardConditionKind kind, CardValue left = null, CardValue right = null, int multiple = 0,
            CardDieRef faceDie = default, bool allDice = false, CardFaceTest faceTest = CardFaceTest.Distinct,
            IReadOnlyList<int> faceSet = null, IReadOnlyList<CardCondition> children = null, IReadOnlyList<CardValue> values = null)
        {
            Kind = kind;
            Left = left;
            Right = right;
            Multiple = multiple;
            FaceDie = faceDie;
            AllDice = allDice;
            FaceTest = faceTest;
            FaceSet = faceSet ?? Array.Empty<int>();
            Children = children ?? Array.Empty<CardCondition>();
            Values = values ?? Array.Empty<CardValue>();
        }

        private static CardCondition Compare(CardConditionKind kind, CardValue left, CardValue right) =>
            new CardCondition(kind, left ?? throw new ArgumentNullException(nameof(left)),
                right ?? throw new ArgumentNullException(nameof(right)));

        public static CardCondition Eq(CardValue left, CardValue right) => Compare(CardConditionKind.Eq, left, right);
        public static CardCondition Ne(CardValue left, CardValue right) => Compare(CardConditionKind.Ne, left, right);
        public static CardCondition Ge(CardValue left, CardValue right) => Compare(CardConditionKind.Ge, left, right);
        public static CardCondition Le(CardValue left, CardValue right) => Compare(CardConditionKind.Le, left, right);
        public static CardCondition Gt(CardValue left, CardValue right) => Compare(CardConditionKind.Gt, left, right);
        public static CardCondition Lt(CardValue left, CardValue right) => Compare(CardConditionKind.Lt, left, right);

        public static CardCondition Odd(CardValue value) =>
            new CardCondition(CardConditionKind.Odd, value ?? throw new ArgumentNullException(nameof(value)));

        public static CardCondition Even(CardValue value) =>
            new CardCondition(CardConditionKind.Even, value ?? throw new ArgumentNullException(nameof(value)));

        public static CardCondition MulOf(CardValue value, int n)
        {
            if (n < 1)
                throw new ArgumentOutOfRangeException(nameof(n));
            return new CardCondition(CardConditionKind.MulOf, value ?? throw new ArgumentNullException(nameof(value)), multiple: n);
        }

        /// <summary>한 주사위의 면 목록 조건.</summary>
        public static CardCondition Faces(CardDieRef die, CardFaceTest test, IEnumerable<int> set = null) =>
            new CardCondition(CardConditionKind.Faces, faceDie: die, faceTest: test, faceSet: FaceSetOf(test, set));

        /// <summary>카드의 모든 주사위(1~k)가 각각 면 목록 조건을 만족한다.</summary>
        public static CardCondition AllFaces(CardFaceTest test, IEnumerable<int> set = null) =>
            new CardCondition(CardConditionKind.Faces, allDice: true, faceTest: test, faceSet: FaceSetOf(test, set));

        private static IReadOnlyList<int> FaceSetOf(CardFaceTest test, IEnumerable<int> set)
        {
            if (test != CardFaceTest.Set)
                return null;
            var list = (set ?? throw new ArgumentNullException(nameof(set))).ToArray();
            if (list.Length == 0)
                throw new ArgumentException("A face set test needs the set.", nameof(set));
            return Array.AsReadOnly(list);
        }

        public static CardCondition All(params CardCondition[] conditions) => Group(CardConditionKind.All, conditions);
        public static CardCondition Any(params CardCondition[] conditions) => Group(CardConditionKind.Any, conditions);

        private static CardCondition Group(CardConditionKind kind, CardCondition[] conditions)
        {
            if (conditions == null || conditions.Length == 0 || conditions.Any(condition => condition == null))
                throw new ArgumentException("A condition group needs conditions.", nameof(conditions));
            return new CardCondition(kind, children: Array.AsReadOnly((CardCondition[])conditions.Clone()));
        }

        public static CardCondition Not(CardCondition condition) =>
            new CardCondition(CardConditionKind.Not,
                children: Array.AsReadOnly(new[] { condition ?? throw new ArgumentNullException(nameof(condition)) }));

        public static CardCondition DistinctValues(params CardValue[] values)
        {
            if (values == null || values.Length < 2 || values.Any(value => value == null))
                throw new ArgumentException("A distinct-values test needs at least two values.", nameof(values));
            return new CardCondition(CardConditionKind.DistinctValues, values: Array.AsReadOnly((CardValue[])values.Clone()));
        }

        internal bool ReadsDamageOutcome =>
            (Left?.ReadsDamageOutcome ?? false) || (Right?.ReadsDamageOutcome ?? false) ||
            Children.Any(child => child.ReadsDamageOutcome) || Values.Any(value => value.ReadsDamageOutcome);
    }

    public enum CardOpKind
    {
        Add,
        Sub,
        Mul,
        Set,
        Half,
        ExtraDamage,
        RandomDamage,
        ExtraBlock,
        HalveBlock,
        SpendBlock,
        Reroll,
        Reuse,
        ResultAdd
    }

    /// <summary>결과(6-6). 불변, 팩터리로만 만든다.</summary>
    public sealed class CardOp
    {
        public CardOpKind Kind { get; }

        /// <summary>눈을 바꾸는 결과(add·sub·mul·set·half)의 대상. SpendBlock은 눈에 더할 대상(addTo), Reuse는 자신 또는 마지막.</summary>
        public CardTarget Target { get; }

        public CardValue Value { get; }
        public CardRound Round { get; }

        /// <summary>RandomDamage의 최소·최대, SpendBlock·Reroll·Reuse의 최대(max).</summary>
        public int Min { get; }
        public int Max { get; }

        /// <summary>Reuse가 한 번 실행할 때 예약하는 횟수.</summary>
        public CardValue Times { get; }

        private CardOp(CardOpKind kind, CardTarget target = default, CardValue value = null, CardRound round = CardRound.Floor,
            int min = 0, int max = 0, CardValue times = null)
        {
            Kind = kind;
            Target = target;
            Value = value;
            Round = round;
            Min = min;
            Max = max;
            Times = times;
        }

        private static CardValue Need(CardValue value) => value ?? throw new ArgumentNullException(nameof(value));

        public static CardOp Add(CardTarget to, CardValue value) => new CardOp(CardOpKind.Add, to, Need(value));
        public static CardOp ResultAdd(CardValue value) => new CardOp(CardOpKind.ResultAdd, value: Need(value));
        public static CardOp Sub(CardTarget to, CardValue value) => new CardOp(CardOpKind.Sub, to, Need(value));
        public static CardOp Mul(CardTarget to, CardValue value) => new CardOp(CardOpKind.Mul, to, Need(value));
        public static CardOp Set(CardTarget to, CardValue value) => new CardOp(CardOpKind.Set, to, Need(value));
        public static CardOp Half(CardTarget to, CardRound round) => new CardOp(CardOpKind.Half, to, round: round);

        /// <summary>결과 뒤 별도 피해 1회(상대 방어도에 막힘). 보정·배율 없음.</summary>
        public static CardOp ExtraDamage(CardValue value) => new CardOp(CardOpKind.ExtraDamage, value: Need(value));

        /// <summary>정수 균등 무작위 피해 1회(min~max 포함, 10009 Q5 임시).</summary>
        public static CardOp RandomDamage(int min, int max)
        {
            if (min < 0 || max < min)
                throw new ArgumentOutOfRangeException(nameof(max));
            return new CardOp(CardOpKind.RandomDamage, min: min, max: max);
        }

        public static CardOp ExtraBlock(CardValue value) => new CardOp(CardOpKind.ExtraBlock, value: Need(value));

        /// <summary>자기 방어도를 절반으로(6-6 <c>halveBlock</c>, who는 own만).</summary>
        public static CardOp HalveBlock(CardRound round) => new CardOp(CardOpKind.HalveBlock, round: round);

        /// <summary>자기 방어도에서 min(max, 방어도)를 빼고 그만큼 눈에 더한다(<paramref name="addTo"/>, 보통 자신).</summary>
        public static CardOp SpendBlock(int max, CardTarget addTo)
        {
            if (max < 0)
                throw new ArgumentOutOfRangeException(nameof(max));
            return new CardOp(CardOpKind.SpendBlock, addTo, max: max);
        }

        /// <summary>재굴림(before 전용): 최대 <paramref name="max"/>회까지 새로 굴려 원래 눈을 바꾸고 이 주사위 단계를 다시 한다.</summary>
        public static CardOp Reroll(int max)
        {
            if (max < 1)
                throw new ArgumentOutOfRangeException(nameof(max));
            return new CardOp(CardOpKind.Reroll, max: max);
        }

        /// <summary>재사용 예약: 대상(자신 또는 마지막)이 이 카드 사용에서 재사용될 수 있는 최대 <paramref name="max"/>회 안에서 <paramref name="times"/>회를 예약한다.</summary>
        public static CardOp Reuse(CardTarget to, CardValue times, int max)
        {
            if (max < 1)
                throw new ArgumentOutOfRangeException(nameof(max));
            return new CardOp(CardOpKind.Reuse, to, times: Need(times), max: max);
        }

        internal bool ReadsDamageOutcome =>
            (Value?.ReadsDamageOutcome ?? false) || (Times?.ReadsDamageOutcome ?? false);
    }
}
