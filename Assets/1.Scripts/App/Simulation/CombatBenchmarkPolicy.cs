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

                if (!card.HasEffect)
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
            // 점수는 네 주사위의 모든 경우(6^4) 위 피해 합이다. 카드는 1~k번만 굴리므로 나머지 주사위의 경우 수를 곱한다.
            // 적의 남은 인력에 따른 조기 종료는 고려하지 않는다(카드 한 장의 기대 피해 순위용).
            bool plain = card.DiceRules.Count == 0 &&
                         card.Steps.All(step => step.Hit == null || step.Hit.Numerator == step.Hit.Denominator);
            if (plain)
            {
                BigInteger sum = BigInteger.Zero;
                foreach (var step in card.Steps)
                {
                    if (step.Hit != null)
                        sum += dice[step.Die - 1].Total * OtherDiceOutcomes;
                }

                return sum;
            }

            int diceCount = card.DiceCount;
            BigInteger unusedOutcomes = BigInteger.Pow(SixSidedDie.FaceCount, CardEvaluator.DiceCount - diceCount);
            var rolls = new BigInteger[diceCount];
            return SumOutcomes(card, outcomes, rolls, 0, BigInteger.One) * unusedOutcomes;
        }

        private static BigInteger SumOutcomes(CardDefinition card, (BigInteger Value, int Count)[][] outcomes,
            BigInteger[] rolls, int index, BigInteger weight)
        {
            if (index == rolls.Length)
                return CardEvaluator.Evaluate(card, rolls).Damage * weight;

            BigInteger total = BigInteger.Zero;
            foreach (var outcome in outcomes[index])
            {
                rolls[index] = outcome.Value;
                total += SumOutcomes(card, outcomes, rolls, index + 1, weight * outcome.Count);
            }

            return total;
        }
    }
}
