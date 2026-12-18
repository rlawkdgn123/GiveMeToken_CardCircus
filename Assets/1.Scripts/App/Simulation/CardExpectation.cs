using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;

namespace Game.App.Simulation
{
    /// <summary>한 카드의 정확한 기대 결과(<see cref="CardExpectation.Measure"/>). 값은 모두 <see cref="CardExpectation.Scale"/>을 곱한 정수다.</summary>
    public readonly struct CardExpectedValue
    {
        /// <summary>기대 피해 × Scale.</summary>
        public BigInteger Damage { get; }

        /// <summary>기대 방어도(카드가 끝난 뒤 자기 방어도, 카드 전 0) × Scale.</summary>
        public BigInteger Block { get; }

        /// <summary>피해 + 방어도(1:1, CARD_SET_1 3절의 V). 벤치마크 정책이 카드를 비교하는 점수.</summary>
        public BigInteger Value => Damage + Block;

        /// <summary>계산에 돌린 굴림·무작위 경로 수(정확 열거의 비용).</summary>
        public long PathCount { get; }

        /// <summary>한 경로에서 굴린 횟수의 최댓값.</summary>
        public int MaxRolls { get; }

        /// <summary>한 경로에서 뽑은 무작위(10009)의 최댓값.</summary>
        public int MaxRandoms { get; }

        internal CardExpectedValue(BigInteger damage, BigInteger block, long pathCount, int maxRolls, int maxRandoms)
        {
            Damage = damage;
            Block = block;
            PathCount = pathCount;
            MaxRolls = maxRolls;
            MaxRandoms = maxRandoms;
        }
    }

    /// <summary>
    /// 카드 한 장의 기대 피해·방어도를 평가기(<see cref="CardEvaluator"/>)로 정확하게 계산한다. 굴림(굴림마다 서로 다른 면 값을
    /// 면 개수 가중치로)과 무작위 피해(10009의 0~30)의 모든 경우를 깊이 우선으로 하나씩 돌려 확률 가중합을 낸다.
    /// 표본이 아니라 정확 계산이라 같은 입력이면 늘 같은 값이다. 조건은 CARD_SET_1 3절 측정과 같다:
    /// 상대 방어도 0, 카드 전 자기 방어도 0, 상대는 죽지 않는다. 기본 카드는 <paramref name="basicBonus"/>(보스 강화, 공·수 같은 값)가 붙는다.
    /// </summary>
    public static class CardExpectation
    {
        private const int MaxRolls = 20;
        private const int MaxRandoms = 4;
        private const int RandomOutcomes = 31;

        /// <summary>정수로 만들기 위한 공통 분모: 6^MaxRolls × 31^MaxRandoms(굴림 6가지·무작위 31가지 확률의 공통 분모).</summary>
        public static readonly BigInteger Scale = BigInteger.Pow(SixSidedDie.FaceCount, MaxRolls) * BigInteger.Pow(RandomOutcomes, MaxRandoms);

        public static CardExpectedValue Measure(CardDefinition card, IReadOnlyList<SixSidedDie> dice, BigInteger basicBonus)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));
            if (dice == null || dice.Count < card.DiceCount || dice.Any(die => die == null))
                throw new ArgumentException("The card needs the dice it rolls.", nameof(dice));
            if (basicBonus.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(basicBonus));

            var side = new EnumerationSide(dice, basicBonus);
            var sums = new Dictionary<(int Rolls, int Randoms), (BigInteger Damage, BigInteger Block)>();
            long paths = 0;
            int maxRolls = 0, maxRandoms = 0;
            do
            {
                side.Begin();
                var result = CardEvaluator.Resolve(card, side);
                if (side.Rolls > MaxRolls || side.Randoms > MaxRandoms)
                    throw new InvalidOperationException($"Card '{card.Id}' rolls too many times to enumerate exactly.");

                paths++;
                maxRolls = Math.Max(maxRolls, side.Rolls);
                maxRandoms = Math.Max(maxRandoms, side.Randoms);
                var key = (side.Rolls, side.Randoms);
                sums.TryGetValue(key, out var sum);
                sums[key] = (sum.Damage + side.Weight * result.DamageDealt, sum.Block + side.Weight * result.OwnBlockAfter);
            }
            while (side.Advance());

            BigInteger damage = BigInteger.Zero, block = BigInteger.Zero;
            foreach (var pair in sums)
            {
                BigInteger factor = BigInteger.Pow(SixSidedDie.FaceCount, MaxRolls - pair.Key.Rolls) *
                                    BigInteger.Pow(RandomOutcomes, MaxRandoms - pair.Key.Randoms);
                damage += pair.Value.Damage * factor;
                block += pair.Value.Block * factor;
            }

            return new CardExpectedValue(damage, block, paths, maxRolls, maxRandoms);
        }

        /// <summary>굴림·무작위를 정해진 경로(선택 번호 목록)대로 돌려 주고, <see cref="Advance"/>로 다음 경로로 넘어가는 편.</summary>
        private sealed class EnumerationSide : ICardSide
        {
            private readonly IReadOnlyList<SixSidedDie> dice;
            private readonly (BigInteger Value, int Count)[][] outcomes;
            private readonly BigInteger basicBonus;
            private readonly List<int> choices = new List<int>();
            private readonly List<int> arities = new List<int>();
            private int position;

            public BigInteger Weight { get; private set; }
            public int Rolls { get; private set; }
            public int Randoms { get; private set; }
            public BigInteger OwnBlock { get; set; }
            public BigInteger OpponentBlock => BigInteger.Zero;

            public EnumerationSide(IReadOnlyList<SixSidedDie> dice, BigInteger basicBonus)
            {
                this.dice = dice;
                this.basicBonus = basicBonus;
                outcomes = dice.Select(die => die.Faces.GroupBy(value => value)
                    .Select(group => (Value: group.Key, Count: group.Count())).ToArray()).ToArray();
            }

            public void Begin()
            {
                position = 0;
                Weight = BigInteger.One;
                Rolls = 0;
                Randoms = 0;
                OwnBlock = BigInteger.Zero;
            }

            /// <summary>방금 돌린 경로의 다음 경로로 넘어간다. 더 없으면 false.</summary>
            public bool Advance()
            {
                choices.RemoveRange(position, choices.Count - position);
                arities.RemoveRange(position, arities.Count - position);
                for (int index = position - 1; index >= 0; index--)
                {
                    if (choices[index] + 1 < arities[index])
                    {
                        choices[index]++;
                        choices.RemoveRange(index + 1, choices.Count - index - 1);
                        arities.RemoveRange(index + 1, arities.Count - index - 1);
                        return true;
                    }
                }

                return false;
            }

            private int Next(int arity)
            {
                if (position == choices.Count)
                {
                    choices.Add(0);
                    arities.Add(arity);
                }
                else
                {
                    arities[position] = arity;
                }

                return choices[position++];
            }

            public BigInteger Roll(int die)
            {
                var set = outcomes[die - 1];
                var outcome = set[Next(set.Length)];
                Rolls++;
                Weight *= outcome.Count;
                return outcome.Value;
            }

            public IReadOnlyList<BigInteger> Faces(int die) => dice[die - 1].Faces;

            public int RandomInclusive(int min, int max)
            {
                int outcome = min + Next(max - min + 1);
                if (max - min + 1 != RandomOutcomes)
                    throw new InvalidOperationException("Only the 0 to 30 random damage can be enumerated exactly.");
                Randoms++;
                return outcome;
            }

            public CardDamageOutcome Damage(BigInteger amount)
            {
                return new CardDamageOutcome(BigInteger.Zero, amount, true);
            }

            public BigInteger BasicBonus(CardDieKind kind) => basicBonus;
        }
    }
}
