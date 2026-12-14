using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;

namespace Game.App.Simulation
{
    internal sealed class CombatBenchmarkPolicy
    {
        private const int OtherDiceOutcomes = SixSidedDie.FaceCount * SixSidedDie.FaceCount * SixSidedDie.FaceCount;
        private const int Outcomes = SixSidedDie.FaceCount * OtherDiceOutcomes;
        private static readonly CardDamageDefinition LegacyBaseDamage = new CardDamageDefinition(new[] { 1 }, 1, 1);
        private readonly Dictionary<CardDefinition, BigInteger> scores = new Dictionary<CardDefinition, BigInteger>();

        public bool CanDamage { get; }

        public CombatBenchmarkPolicy(CombatData balance, CombatBuildSnapshot snapshot, BigInteger baseBonus)
        {
            if (balance.BattleSetup == null || snapshot.Deck.Count < balance.BattleSetup.OpeningHandCount)
                throw new ArgumentException("The benchmark snapshot must fill the opening hand.", nameof(snapshot));

            var outcomes = snapshot.Dice.Select(die => die.Faces.GroupBy(value => value)
                .Select(group => (Value: group.Key, Count: group.Count())).ToArray()).ToArray();
            foreach (var definition in snapshot.Deck)
            {
                bool isBase = definition.Id == balance.BaseCard.Id;
                var card = isBase ? balance.BaseCard : definition;
                if (scores.ContainsKey(card))
                    continue;

                if (card.Damage == null && !isBase)
                    throw new ArgumentException($"Benchmark card '{card.Id}' has no implemented damage.", nameof(snapshot));

                BigInteger score = SumDamage(card, snapshot.Dice, outcomes);
                if (isBase)
                    score += baseBonus * Outcomes;
                scores.Add(card, score);
                CanDamage |= score.Sign > 0;
            }
        }

        public int ChooseCard(BattleState battle)
        {
            int best = 0;
            for (int index = 1; index < battle.Hand.Count; index++)
            {
                if (IsBetter(battle.Hand[index].Definition, battle.Hand[best].Definition, battle.PlayerHealth))
                    best = index;
            }

            return best;
        }

        private bool IsBetter(CardDefinition candidate, CardDefinition current, BigInteger health)
        {
            bool candidateSafe = health > candidate.Cost;
            bool currentSafe = health > current.Cost;
            if (candidateSafe != currentSafe)
                return candidateSafe;

            BigInteger candidateDamage = scores[candidate];
            BigInteger currentDamage = scores[current];
            bool candidateFreeDamage = candidate.Cost == 0 && candidateDamage.Sign > 0;
            bool currentFreeDamage = current.Cost == 0 && currentDamage.Sign > 0;
            if (candidateFreeDamage != currentFreeDamage)
                return candidateFreeDamage;

            if (!candidateFreeDamage)
            {
                int efficiency = (candidateDamage * Math.Max(current.Cost, 1))
                    .CompareTo(currentDamage * Math.Max(candidate.Cost, 1));
                if (efficiency != 0)
                    return efficiency > 0;
            }

            int damage = candidateDamage.CompareTo(currentDamage);
            return damage != 0 ? damage > 0 : candidate.Cost < current.Cost;
        }

        private static BigInteger SumDamage(CardDefinition card, IReadOnlyList<SixSidedDie> dice,
            (BigInteger Value, int Count)[][] outcomes)
        {
            var damage = card.Damage ?? LegacyBaseDamage;
            if (card.DiceRules.Count == 0 && damage.Numerator == damage.Denominator)
            {
                BigInteger sum = BigInteger.Zero;
                foreach (int die in damage.Dice)
                    sum += dice[die - 1].Total * OtherDiceOutcomes;

                return sum;
            }

            BigInteger total = BigInteger.Zero;
            var rolls = new BigInteger[CardEvaluator.DiceCount];
            foreach (var first in outcomes[0])
            foreach (var second in outcomes[1])
            foreach (var third in outcomes[2])
            foreach (var fourth in outcomes[3])
            {
                rolls[0] = first.Value;
                rolls[1] = second.Value;
                rolls[2] = third.Value;
                rolls[3] = fourth.Value;
                total += CardEvaluator.Evaluate(card, rolls).Damage * (first.Count * second.Count * third.Count * fourth.Count);
            }

            return total;
        }
    }
}
