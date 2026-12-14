using System;
using System.Collections.Generic;
using System.Numerics;

namespace Game.Core.Combat
{
    public sealed class CardDamageDefinition
    {
        public IReadOnlyList<int> Dice { get; }
        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        public CardDamageDefinition(IEnumerable<int> dice, BigInteger numerator, BigInteger denominator)
        {
            var diceList = new List<int>(dice ?? throw new ArgumentNullException(nameof(dice)));
            if (diceList.Count == 0 || diceList.Exists(die => die < 1 || die > CardEvaluator.DiceCount))
                throw new ArgumentException("Card damage needs valid one-based die numbers.", nameof(dice));
            if (new HashSet<int>(diceList).Count != diceList.Count)
                throw new ArgumentException("Card damage cannot list the same die twice.", nameof(dice));
            if (numerator.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(numerator));
            if (denominator.Sign <= 0)
                throw new ArgumentOutOfRangeException(nameof(denominator));

            Dice = diceList.AsReadOnly();
            Numerator = numerator;
            Denominator = denominator;
        }

        internal BigInteger Evaluate(IReadOnlyList<BigInteger> adjustedRolls)
        {
            BigInteger sum = BigInteger.Zero;
            foreach (int die in Dice)
                sum += adjustedRolls[die - 1];

            return sum * Numerator / Denominator;
        }
    }

    public sealed class CardEvaluation
    {
        public IReadOnlyList<BigInteger> RawRolls { get; }
        public IReadOnlyList<BigInteger> AdjustedRolls { get; }
        public BigInteger Damage { get; }

        internal CardEvaluation(BigInteger[] rawRolls, BigInteger[] adjustedRolls, BigInteger damage)
        {
            RawRolls = Array.AsReadOnly(rawRolls);
            AdjustedRolls = Array.AsReadOnly(adjustedRolls);
            Damage = damage;
        }
    }

    public static class CardEvaluator
    {
        public const int DiceCount = 4;
        private static readonly CardDamageDefinition LegacyBaseDamage = new CardDamageDefinition(new[] { 1 }, 1, 1);

        public static CardEvaluation Evaluate(CardDefinition card, IReadOnlyList<BigInteger> rawRolls)
        {
            if (rawRolls == null)
                throw new ArgumentNullException(nameof(rawRolls));
            if (rawRolls.Count != DiceCount)
                throw new ArgumentException("A card needs exactly four die rolls.", nameof(rawRolls));

            return Evaluate(card, index => rawRolls[index], allowLegacyBaseDamage: false);
        }

        internal static CardEvaluation Evaluate(CardDefinition card, Func<int, BigInteger> roll, bool allowLegacyBaseDamage)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));

            var damage = card.Damage ?? (allowLegacyBaseDamage ? LegacyBaseDamage : null);
            if (damage == null)
                throw new NotSupportedException($"Card '{card.Id}' has no implemented effect.");

            var rawRolls = new BigInteger[DiceCount];
            var adjustedRolls = new BigInteger[DiceCount];
            var pending = new List<CardDiceRule>[DiceCount];
            for (int index = 0; index < DiceCount; index++)
            {
                BigInteger face = roll(index);
                if (face.Sign < 0)
                    throw new ArgumentOutOfRangeException(nameof(roll), "A die roll cannot be negative.");

                rawRolls[index] = face;
                if (pending[index] != null)
                {
                    foreach (var rule in pending[index])
                        face = rule.Apply(face);
                }

                foreach (var rule in card.DiceRules)
                {
                    if (rule.SourceDie != index + 1 || !rule.Matches(face))
                        continue;

                    var (start, end) = rule.Target.GetRange(index);
                    for (int target = start; target < end; target++)
                    {
                        if (target == index)
                            face = rule.Apply(face);
                        else
                            (pending[target] ??= new List<CardDiceRule>()).Add(rule);
                    }
                }

                adjustedRolls[index] = face;
            }

            return new CardEvaluation(rawRolls, adjustedRolls, damage.Evaluate(adjustedRolls));
        }
    }
}
