using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Dice;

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
        /// 코어 평가기의 정확 기대값(CardExpectation)으로 구한다. 덱 안의 모든 카드는 같은 빈도로 나온다고 본다(연쇄·순서는 평균에 영향 없음).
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

        /// <summary>
        /// 카드 한 장의 기대 타격: 코어 평가기(<see cref="CardEvaluator.Resolve"/>)가 정확 열거로 낸 기대 피해
        /// (App <see cref="CardExpectation.Measure"/>, 주사위마다 면 균등·무작위 피해 균등, 상대 방어도 0). 평가 로직은 코어 것을 그대로 쓴다.
        /// 확인한 조건(팀장 승인): ① basicBonus = 0 — 코어 <c>EnemySide.BasicBonus</c>가 0이라 같다. ② 압력은 <c>Damage</c>만 쓴다
        /// (<c>Block</c>은 쓰지 않는다. 턴당 적 방어도 T99·T115 열이 생기면 그쪽이 <c>Block</c>을 쓴다). ③ <c>Damage</c>는 경로 가중합 × <see cref="CardExpectation.Scale"/>
        /// 정수이므로 <c>Scale</c>로 나눠 기대값으로 쓴다(<c>CardExpectation.cs</c> 주석: 값은 모두 Scale을 곱한 정수).
        /// 적 편은 <c>Damage()</c>가 항상 계속(Pending), 측정 편도 상대 방어도 0·항상 계속이라 피해 합이 같다.
        /// </summary>
        public static double ExpectedHit(CardDefinition card, IReadOnlyList<IReadOnlyList<int>> diceFaces)
        {
            var dice = diceFaces.Select(faces => new SixSidedDie(faces)).ToArray();
            var expected = CardExpectation.Measure(card, dice, BigInteger.Zero);
            return (double)expected.Damage / (double)CardExpectation.Scale;
        }
    }
}
