using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;

namespace BalanceTuner.Eval.Default
{
    /// <summary>행 하나의 압력(ENEMY_DECK_1 2-1절): 턴당 기대 타격 합 E ÷ 평균 K. 눈 균등 정확 계산(전체 면 조합 평균).</summary>
    public sealed class RowPressure
    {
        /// <summary>덱 목록 순서대로 카드 한 장의 기대 타격(레버리지 전).</summary>
        public IReadOnlyList<double> CardExpected { get; }

        /// <summary>덱 카드 한 장 기대 타격의 평균(덱 목록 전체 균등).</summary>
        public double MeanCardHit { get; }

        /// <summary>턴당 평균 장수(순환은 평균, 전환 전 기준).</summary>
        public double MeanPlays { get; }

        /// <summary>턴당 기대 타격 합 E = 평균 장수 × 카드 한 장 기대 타격(보스 전환 전 기준).</summary>
        public double TurnHit { get; }

        /// <summary>평균 K(순환은 평균, 감소는 첫 4턴 평균, 전환 전 기준).</summary>
        public double MeanCount { get; }

        /// <summary>압력 P = E ÷ 평균 K.</summary>
        public double Pressure { get; }

        internal RowPressure(IReadOnlyList<double> cardExpected, double meanPlays, double meanCount)
        {
            CardExpected = cardExpected;
            MeanCardHit = cardExpected.Average();
            MeanPlays = meanPlays;
            TurnHit = meanPlays * MeanCardHit;
            MeanCount = meanCount;
            Pressure = TurnHit / meanCount;
        }
    }

    public static class PressureCalculator
    {
        private const int DecreaseWindow = 4;

        /// <summary>
        /// 적 덱 행의 압력. 카드 한 장의 기대 타격은 그 카드의 1~k번 주사위 모든 면 조합(주사위마다 6면 균등)을
        /// <see cref="CardEvaluator.Evaluate"/>로 평가해 평균한다. 덱 안의 모든 카드는 같은 빈도로 나온다고 본다(연쇄·순서는 평균에 영향 없음).
        /// </summary>
        public static RowPressure Compute(EnemyDeckSpec spec, Func<string, CardDefinition> cardById)
        {
            var cache = new Dictionary<string, double>(StringComparer.Ordinal);
            var expected = new List<double>(spec.CardIds.Count);
            foreach (string id in spec.CardIds)
            {
                if (!cache.TryGetValue(id, out double value))
                {
                    var card = cardById(id) ?? throw new ArgumentException($"Card '{id}' is not in the catalog.");
                    cache[id] = value = ExpectedHit(card, spec.DiceFaces);
                }
                expected.Add(value);
            }

            double meanPlays = spec.PlaysPerTurn.Average();
            double meanCount = spec.RefillShape == EnemyRefillShape.Decrease
                ? Enumerable.Range(0, DecreaseWindow).Average(turn => spec.Refill.ValueAt(turn))
                : spec.RefillValues.Average();
            return new RowPressure(expected, meanPlays, meanCount);
        }

        /// <summary>카드 한 장의 기대 타격: 1~k번 주사위의 모든 면 조합 평균(타격마다 내림 포함, 코어 평가 그대로).</summary>
        public static double ExpectedHit(CardDefinition card, IReadOnlyList<IReadOnlyList<int>> diceFaces)
        {
            int dice = card.DiceCount;
            int faces = EnemyDeckDefinition.FacesPerDie;
            var rolls = new BigInteger[dice];
            var index = new int[dice];
            BigInteger sum = BigInteger.Zero;
            long combinations = 1;
            for (int die = 0; die < dice; die++)
                combinations *= faces;

            for (long combination = 0; combination < combinations; combination++)
            {
                long rest = combination;
                for (int die = 0; die < dice; die++)
                {
                    index[die] = (int)(rest % faces);
                    rest /= faces;
                    rolls[die] = diceFaces[die][index[die]];
                }

                sum += CardEvaluator.Evaluate(card, rolls).Damage;
            }

            return (double)sum / combinations;
        }
    }
}
