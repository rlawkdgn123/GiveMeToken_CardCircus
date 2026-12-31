using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core.Combat
{
    /// <summary>카드 등급(T102): 기본(10000·10100), 일반(비용 3·가격 6), 강한(비용 4·가격 10).</summary>
    public enum CardTier
    {
        Basic,
        Normal,
        Strong
    }

    /// <summary>주사위 종류(T99): 공은 눈만큼 피해, 수는 눈만큼 방어도.</summary>
    public enum CardDieKind
    {
        Attack,
        Guard
    }

    /// <summary>굴림 방식(6-1 1단계): 한 번, n번 굴려 큰 값, n번 굴려 작은 값.</summary>
    public enum CardRollMode
    {
        Single,
        MaxOf,
        MinOf
    }

    public enum CardPhase
    {
        Before,
        After
    }

    /// <summary>굴림 방식과 횟수 n. 고른 값이 원래 눈이다.</summary>
    public readonly struct CardRoll
    {
        public CardRollMode Mode { get; }

        private readonly int count;

        /// <summary>굴리는 횟수 n(Single이면 1, default(CardRoll)도 1).</summary>
        public int Count => Mode == CardRollMode.Single ? 1 : count;

        private CardRoll(CardRollMode mode, int count)
        {
            Mode = mode;
            this.count = count;
        }

        public static CardRoll Single => new CardRoll(CardRollMode.Single, 1);

        public static CardRoll MaxOf(int count)
        {
            if (count < 2)
                throw new ArgumentOutOfRangeException(nameof(count));
            return new CardRoll(CardRollMode.MaxOf, count);
        }

        public static CardRoll MinOf(int count)
        {
            if (count < 2)
                throw new ArgumentOutOfRangeException(nameof(count));
            return new CardRoll(CardRollMode.MinOf, count);
        }

        /// <summary>default(CardRoll)도 한 번 굴림이다.</summary>
        internal int RollCount => Count;
    }

    /// <summary>
    /// 주사위 하나의 효과 한 줄(6-3 <c>effects[]</c>): 단계(before·after), 조건(null = 늘), 참일 때 결과(<see cref="Do"/>),
    /// 거짓일 때 결과(<see cref="Else"/>), 최초 사용 때만(<see cref="FirstUseOnly"/>, 재사용 중에는 판정하지 않음).
    /// </summary>
    public sealed class CardEffect
    {
        public CardPhase Phase { get; }
        public CardCondition Condition { get; }
        public IReadOnlyList<CardOp> Do { get; }
        public IReadOnlyList<CardOp> Else { get; }
        public bool FirstUseOnly { get; }

        public CardEffect(CardPhase phase, CardCondition condition, IEnumerable<CardOp> @do, IEnumerable<CardOp> @else = null,
            bool firstUseOnly = false)
        {
            if (!Enum.IsDefined(typeof(CardPhase), phase))
                throw new ArgumentOutOfRangeException(nameof(phase));
            var doList = (@do ?? throw new ArgumentNullException(nameof(@do))).ToArray();
            var elseList = (@else ?? Array.Empty<CardOp>()).ToArray();
            if (doList.Length == 0)
                throw new ArgumentException("An effect needs at least one result.", nameof(@do));
            if (doList.Any(op => op == null) || elseList.Any(op => op == null))
                throw new ArgumentException("An effect cannot contain a missing result.");
            if (elseList.Length > 0 && condition == null)
                throw new ArgumentException("An else branch needs a condition.", nameof(@else));

            Phase = phase;
            Condition = condition;
            Do = Array.AsReadOnly(doList);
            Else = Array.AsReadOnly(elseList);
            FirstUseOnly = firstUseOnly;
        }

        public static CardEffect Before(CardCondition condition, params CardOp[] @do) =>
            new CardEffect(CardPhase.Before, condition, @do);

        public static CardEffect After(CardCondition condition, params CardOp[] @do) =>
            new CardEffect(CardPhase.After, condition, @do);

        internal bool ReadsDamageOutcome =>
            (Condition?.ReadsDamageOutcome ?? false) || Do.Any(op => op.ReadsDamageOutcome) || Else.Any(op => op.ReadsDamageOutcome);
    }

    /// <summary>카드의 주사위 하나(1번부터). 공·수, 굴림 방식, 순서 있는 효과 목록.</summary>
    public sealed class CardDie
    {
        /// <summary>주사위 번호(1부터).</summary>
        public int Number { get; }

        public CardDieKind Kind { get; }
        public CardRoll Roll { get; }
        public IReadOnlyList<CardEffect> Effects { get; }

        public CardDie(int number, CardDieKind kind, CardRoll roll = default, IEnumerable<CardEffect> effects = null)
        {
            if (number < 1 || number > CardEvaluator.DiceCount)
                throw new ArgumentOutOfRangeException(nameof(number));
            if (!Enum.IsDefined(typeof(CardDieKind), kind))
                throw new ArgumentOutOfRangeException(nameof(kind));
            var list = (effects ?? Array.Empty<CardEffect>()).ToArray();
            if (list.Any(effect => effect == null))
                throw new ArgumentException("A die cannot contain a missing effect.", nameof(effects));

            Number = number;
            Kind = kind;
            Roll = roll;
            Effects = Array.AsReadOnly(list);
        }
    }

    /// <summary>
    /// 카드 정의(N41·N43·T105, CARD_SET_1 6절). 카드는 1~k번 주사위(k = 1~4)를 순서대로 처리한다. 이름·문구는 문자열 표
    /// (<c>card.{id}.name</c>, <c>card.{id}.text</c>)라 모델에 없다. 만들 때 참조·대상·재굴림 위치를 검증해 잘못된 카드는 예외로 거절한다.
    /// </summary>
    public sealed class CardDefinition
    {
        public string Id { get; }
        public CardTier Tier { get; }
        public int Cost { get; }

        /// <summary>상점 가격. 기본 카드는 null.</summary>
        public int? Price { get; }

        /// <summary>상점 카드 제거 목록에서 고를 수 있는가(T104). 기본 카드는 false.</summary>
        public bool Removable { get; }

        /// <summary>주사위 1~k번(길이 k, 1~4).</summary>
        public IReadOnlyList<CardDie> Dice { get; }

        public int DiceCount => Dice.Count;

        public bool IsBasic => Tier == CardTier.Basic;

        /// <summary>호환용: 이름은 문자열 표에 있으므로 id를 돌려준다.</summary>
        public string Name => DraftName ?? Id;
        public int DraftNumber { get; }
        public string DraftName { get; }
        public string DraftText { get; }
        public string DraftRarity { get; }
        public CardCycle Cycle { get; }

        /// <summary>
        /// 이 카드가 막힌 양·막히지 않은 양을 읽는가(30005·30105). 적 덱에는 넣을 수 없다(적 편 막힘은 미정, 6-2).
        /// 적 덱을 만들 때 검사해 예외를 던진다.
        /// </summary>
        public bool ReadsDamageOutcome { get; }

        public CardDefinition(string id, CardTier tier, int cost, int? price, bool removable, IEnumerable<CardDie> dice,
            CardCycle cycle = null, string draftName = null, string draftText = null, string draftRarity = null, int draftNumber = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A card ID is required.", nameof(id));
            if (!Enum.IsDefined(typeof(CardTier), tier))
                throw new ArgumentOutOfRangeException(nameof(tier));
            if (cost < 0)
                throw new ArgumentOutOfRangeException(nameof(cost));
            if (price.HasValue && price.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(price));
            var list = (dice ?? throw new ArgumentNullException(nameof(dice))).ToArray();
            if (list.Length < 1 || list.Length > CardEvaluator.DiceCount)
                throw new ArgumentException($"Card '{id}' needs one to four dice.", nameof(dice));
            for (int index = 0; index < list.Length; index++)
            {
                if (list[index] == null)
                    throw new ArgumentException($"Card '{id}' cannot contain a missing die.", nameof(dice));
                if (list[index].Number != index + 1)
                    throw new ArgumentException($"Card '{id}' dice must be numbered 1 to k in order.", nameof(dice));
            }

            Id = id;
            Cycle = cycle ?? CardCycle.None;
            DraftNumber = draftNumber;
            DraftName = draftName;
            DraftText = draftText;
            DraftRarity = draftRarity;
            Tier = tier;
            Cost = cost;
            Price = price;
            Removable = removable;
            Dice = Array.AsReadOnly(list);
            CardValidator.Validate(this);
            ReadsDamageOutcome = list.Any(die => die.Effects.Any(effect => effect.ReadsDamageOutcome));
        }
    }

    /// <summary>카드를 만들 때의 구조 검증(참조 가능한 주사위, 대상 위치, before 전용 결과).</summary>
    internal static class CardValidator
    {
        public static void Validate(CardDefinition card)
        {
            int k = card.DiceCount;
            foreach (var die in card.Dice)
            {
                int n = die.Number;
                foreach (var effect in die.Effects)
                {
                    if (effect.Condition != null)
                        Condition(card, n, k, effect.Condition);
                    foreach (var op in effect.Do.Concat(effect.Else))
                        Op(card, n, k, effect.Phase, op);
                }
            }
        }

        private static ArgumentException Fail(CardDefinition card, int n, string message) =>
            new ArgumentException($"Card '{card.Id}' die {n}: {message}");

        /// <summary>눈 참조(cur·orig)는 자신과 앞 주사위만 가리킬 수 있다(아직 굴리지 않은 주사위는 눈이 없다).</summary>
        private static void RolledDie(CardDefinition card, int n, int k, CardDieRef die, string what)
        {
            int target = die.ResolveNumber(n);
            if (die.Kind == CardDieRefKind.Prev && n < 2)
                throw Fail(card, n, $"{what} cannot use the previous die of die 1.");
            if (target < 1 || target > n)
                throw Fail(card, n, $"{what} refers to die {target}, which is not rolled yet.");
        }

        private static void AnyDie(CardDefinition card, int n, int k, CardDieRef die, string what)
        {
            int target = die.ResolveNumber(n);
            if (die.Kind == CardDieRefKind.Prev && n < 2)
                throw Fail(card, n, $"{what} cannot use the previous die of die 1.");
            if (target < 1 || target > k)
                throw Fail(card, n, $"{what} refers to die {target}, which is outside the card.");
        }

        private static void RolledList(CardDefinition card, int n, IReadOnlyList<int> dice, string what)
        {
            if (dice.Any(die => die < 1 || die > n))
                throw Fail(card, n, $"{what} lists a die that is not rolled yet.");
        }

        private static void Value(CardDefinition card, int n, int k, CardValue value)
        {
            switch (value.Kind)
            {
                case CardValueKind.Cur:
                case CardValueKind.Orig:
                    RolledDie(card, n, k, value.Die, value.Kind.ToString());
                    break;
                case CardValueKind.FaceMax:
                case CardValueKind.FaceMin:
                case CardValueKind.FaceSpread:
                    AnyDie(card, n, k, value.Die, value.Kind.ToString());
                    break;
                case CardValueKind.MinCur:
                case CardValueKind.SumOrig:
                case CardValueKind.CountCur:
                case CardValueKind.LostSum:
                    RolledList(card, n, value.Dice, value.Kind.ToString());
                    break;
            }

            if (value.Left != null) Value(card, n, k, value.Left);
            if (value.Right != null) Value(card, n, k, value.Right);
            foreach (var operand in value.Operands) Value(card, n, k, operand);
        }

        private static void Condition(CardDefinition card, int n, int k, CardCondition condition)
        {
            if (condition.Left != null) Value(card, n, k, condition.Left);
            if (condition.Right != null) Value(card, n, k, condition.Right);
            foreach (var value in condition.Values) Value(card, n, k, value);
            foreach (var child in condition.Children) Condition(card, n, k, child);
            if (condition.Kind == CardConditionKind.Faces && !condition.AllDice)
                AnyDie(card, n, k, condition.FaceDie, "Faces");
        }

        private static void Target(CardDefinition card, int n, CardTarget target)
        {
            if (target.Kind == CardTargetKind.Die && target.Number < n)
                throw Fail(card, n, $"target die {target.Number} is already resolved.");
        }

        private static void Op(CardDefinition card, int n, int k, CardPhase phase, CardOp op)
        {
            if (op.Value != null) Value(card, n, k, op.Value);
            if (op.Times != null) Value(card, n, k, op.Times);
            switch (op.Kind)
            {
                case CardOpKind.ResultAdd:
                    if (phase != CardPhase.Before) throw Fail(card, n, "result modifiers must precede resolution.");
                    break;
                case CardOpKind.Add:
                case CardOpKind.Sub:
                case CardOpKind.Mul:
                case CardOpKind.Set:
                case CardOpKind.Half:
                case CardOpKind.SpendBlock:
                    Target(card, n, op.Target);
                    break;
                case CardOpKind.Reroll:
                    if (phase != CardPhase.Before)
                        throw Fail(card, n, "reroll is only allowed in the before phase.");
                    break;
                case CardOpKind.Reuse:
                    if (op.Target.Kind != CardTargetKind.Self && op.Target.Kind != CardTargetKind.Last)
                        throw Fail(card, n, "reuse targets only self or last.");
                    break;
            }
        }
    }
}
