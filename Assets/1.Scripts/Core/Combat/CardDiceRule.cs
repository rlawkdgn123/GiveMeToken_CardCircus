using System;
using System.Collections.Generic;
using System.Numerics;

namespace Game.Core.Combat
{
    public readonly struct CardDiceTarget
    {
        private enum Kind
        {
            Self,
            SingleDie,
            AllFollowing
        }

        private readonly Kind kind;
        private readonly int die;

        public static CardDiceTarget Self => default;
        public static CardDiceTarget AllFollowing => new CardDiceTarget(Kind.AllFollowing, 0);

        private CardDiceTarget(Kind kind, int die)
        {
            this.kind = kind;
            this.die = die;
        }

        public static CardDiceTarget Die(int oneBased)
        {
            if (oneBased < 1 || oneBased > CardEvaluator.DiceCount)
                throw new ArgumentOutOfRangeException(nameof(oneBased));

            return new CardDiceTarget(Kind.SingleDie, oneBased);
        }

        /// <summary>대상 주사위 범위(0부터, 끝 제외). 카드의 주사위 수 k 밖은 잘라 낸다(대상이 k 밖이면 무시, CARD_SET_1 1절).</summary>
        internal (int Start, int End) GetRange(int sourceIndex, int diceCount)
        {
            var (start, end) = kind switch
            {
                Kind.SingleDie => (die - 1, die),
                Kind.AllFollowing => (sourceIndex + 1, diceCount),
                _ => (sourceIndex, sourceIndex + 1)
            };
            return (start, Math.Min(end, diceCount));
        }

        /// <summary>출처 주사위(1부터)와 카드의 주사위 수 k에서 이 대상이 가리키는 주사위 번호(1부터, k 밖 제외). 표시·검증용.</summary>
        public IReadOnlyList<int> GetDice(int sourceDie, int diceCount)
        {
            var (start, end) = GetRange(sourceDie - 1, diceCount);
            var dice = new List<int>();
            for (int index = start; index < end; index++)
                dice.Add(index + 1);
            return dice.AsReadOnly();
        }
    }

    public sealed class CardRuleRegistry
    {
        internal static readonly CardRuleRegistry Standard = CreateStandard();

        private readonly Dictionary<string, Func<BigInteger, BigInteger, bool>> conditions =
            new Dictionary<string, Func<BigInteger, BigInteger, bool>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<BigInteger, BigInteger, BigInteger>> operations =
            new Dictionary<string, Func<BigInteger, BigInteger, BigInteger>>(StringComparer.Ordinal);

        public static CardRuleRegistry CreateStandard()
        {
            var registry = new CardRuleRegistry();
            registry.RegisterCondition("always", (_, _) => true);
            registry.RegisterCondition("odd", (face, _) => !face.IsEven);
            registry.RegisterCondition("even", (face, _) => face.IsEven);
            registry.RegisterCondition("ge", (face, threshold) => face >= threshold);
            registry.RegisterCondition("le", (face, threshold) => face <= threshold);
            registry.RegisterOperation("add", BigInteger.Add);
            registry.RegisterOperation("mul", BigInteger.Multiply);
            return registry;
        }

        public void RegisterCondition(string name, Func<BigInteger, BigInteger, bool> test)
        {
            conditions.Add(name, test ?? throw new ArgumentNullException(nameof(test)));
        }

        public void RegisterOperation(string name, Func<BigInteger, BigInteger, BigInteger> apply)
        {
            operations.Add(name, apply ?? throw new ArgumentNullException(nameof(apply)));
        }

        internal Func<BigInteger, BigInteger, bool> GetCondition(string name)
        {
            if (name == null || !conditions.TryGetValue(name, out var condition))
                throw new ArgumentException($"Unknown card condition '{name}'.", nameof(name));

            return condition;
        }

        internal Func<BigInteger, BigInteger, BigInteger> GetOperation(string name)
        {
            if (name == null || !operations.TryGetValue(name, out var operation))
                throw new ArgumentException($"Unknown card operation '{name}'.", nameof(name));

            return operation;
        }
    }

    public sealed class CardDiceRule
    {
        private readonly Func<BigInteger, BigInteger, bool> test;
        private readonly Func<BigInteger, BigInteger, BigInteger> apply;

        public int SourceDie { get; }
        public string Condition { get; }
        public BigInteger ConditionValue { get; }
        public CardDiceTarget Target { get; }
        public string Operation { get; }
        public BigInteger Operand { get; }

        public CardDiceRule(int sourceDie, string condition, BigInteger conditionValue, CardDiceTarget target,
            string operation, BigInteger operand, CardRuleRegistry registry = null)
        {
            if (sourceDie < 1 || sourceDie > CardEvaluator.DiceCount)
                throw new ArgumentOutOfRangeException(nameof(sourceDie));
            if (target.GetRange(sourceDie - 1, CardEvaluator.DiceCount).Start < sourceDie - 1)
                throw new ArgumentException("A card rule cannot affect a die that has already been resolved.", nameof(target));
            if (operand.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(operand));

            registry ??= CardRuleRegistry.Standard;
            test = registry.GetCondition(condition);
            apply = registry.GetOperation(operation);
            SourceDie = sourceDie;
            Condition = condition;
            ConditionValue = conditionValue;
            Target = target;
            Operation = operation;
            Operand = operand;
        }

        internal bool Matches(BigInteger face) => test(face, ConditionValue);

        internal BigInteger Apply(BigInteger face)
        {
            BigInteger result = apply(face, Operand);
            if (result.Sign < 0)
                throw new InvalidOperationException($"Card operation '{Operation}' generated a negative die value.");

            return result;
        }
    }
}
