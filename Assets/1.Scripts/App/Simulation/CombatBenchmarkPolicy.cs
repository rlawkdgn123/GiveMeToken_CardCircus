using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;

namespace Game.App.Simulation
{
    /// <summary>
    /// 벤치마크 봇의 카드 고르기. T132(기획 D-006): 점수 = 기대 피해 + min(기대 방어도, 아직 안 막힌 기대 피해).
    /// 방어도는 앞으로 올 공격을 막는 만큼만 값이 있다 — 예고된 적 행동이 약하거나 이미 방어도가 충분하면 수비 카드는 피해 점수만 받는다.
    /// 점수는 카드를 고를 때마다 그 순간의 상태(예고 카드·레버리지·내 방어도)로 다시 계산한다. 카드별 (기대 피해, 기대 방어도)는 정확 계산이라 한 번만 캐시한다.
    /// </summary>
    public sealed class CombatBenchmarkPolicy
    {
        private readonly Dictionary<string, (BigInteger Damage, BigInteger Block)> expectations =
            new Dictionary<string, (BigInteger, BigInteger)>(StringComparer.Ordinal);

        // 적 카드 한 장의 기대 타격(× Scale). 열쇠 = 적 주사위 면 + 카드 id(정책은 여러 적 행이 나눠 쓴다).
        private readonly Dictionary<(string Faces, string Card), BigInteger> enemyHits =
            new Dictionary<(string, string), BigInteger>();

        /// <summary>덱에 피해를 줄 수 있는 카드(기대 피해 > 0)가 하나라도 있는가. 없으면 전투는 교착으로 처리한다.</summary>
        public bool CanDamage { get; }

        public CombatBenchmarkPolicy(CombatData balance, CombatBuildSnapshot snapshot, BigInteger baseBonus)
        {
            if (balance.BattleSetup == null || snapshot.Deck.Count < balance.BattleSetup.OpeningHandCount)
                throw new ArgumentException("The benchmark snapshot must fill the opening hand.", nameof(snapshot));

            // 카드 id로 찾는다(전투가 같은 카드의 다른 인스턴스를 쓸 수 있다). 기대 피해·방어도는 평가기로 정확히 계산한다(CARD_SET_1 3절 측정과 같은
            // 조건: 카드 전 방어도·상대 방어도 0, 적 인력 무한). 기본 카드는 보스 강화(baseBonus)가 붙는다. 적의 남은 인력에 따른 조기 종료는 고려하지 않는다.
            foreach (var card in snapshot.Deck)
            {
                if (expectations.ContainsKey(card.Id))
                    continue;

                var expected = CardExpectation.Measure(card, snapshot.Dice, baseBonus);
                expectations.Add(card.Id, (expected.Damage, expected.Block));
                CanDamage |= expected.Damage.Sign > 0;
            }
        }

        public int ChooseCard(BattleState battle)
        {
            BigInteger cap = UnblockedExpectedDamage(battle) * CardExpectation.Scale; // 방어도 점수의 상한(× Scale), 카드를 고를 때마다 새로
            int best = 0;
            for (int index = 1; index < battle.Hand.Count; index++)
            {
                if (IsBetter(battle.Hand[index].Definition, battle.Hand[best].Definition, battle.PlayerHealth, cap))
                    best = index;
            }

            return best;
        }

        /// <summary>카드 한 장의 지금 점수(× <see cref="CardExpectation.Scale"/>) = 기대 피해 + min(기대 방어도, 아직 안 막힌 기대 피해).</summary>
        public BigInteger Score(CardDefinition card, BattleState battle) =>
            Score(card, UnblockedExpectedDamage(battle) * CardExpectation.Scale);

        /// <summary>
        /// 아직 안 막힌 기대 피해(정수) = max(0, ceil(예고된 적 행동의 기대 타격 합 × 레버리지) − 지금 내 방어도).
        /// 덱 행 적은 예고 카드(<see cref="BattleState.EnemyForecast"/>)마다 적 주사위 면으로 정확히 센 기대 타격(평가기로 굴림·무작위 전 경로 열거, 카드끼리는 독립으로 더함 —
        /// 한 턴의 카드들이 적 방어도·상대 방어도로 서로 영향을 주는 경우는 무시하는 근사)의 합이고, 덱 없는 옛 적은 공격 주사위 수 × 눈 평균이다.
        /// </summary>
        public BigInteger UnblockedExpectedDamage(BattleState battle)
        {
            BigInteger hits = ExpectedEnemyHits(battle);
            BigInteger denominator = 10 * CardExpectation.Scale;
            BigInteger incoming = (hits * battle.LeverageTenths + denominator - 1) / denominator; // 올림(기대 타격은 0 이상)
            return BigInteger.Max(BigInteger.Zero, incoming - battle.PlayerBlock);
        }

        private BigInteger Score(CardDefinition card, BigInteger cap)
        {
            var expected = expectations[card.Id];
            return expected.Damage + BigInteger.Min(expected.Block, cap);
        }

        /// <summary>예고된 적 행동의 기대 타격 합(레버리지 전) × Scale.</summary>
        private BigInteger ExpectedEnemyHits(BattleState battle)
        {
            if (battle.EnemyDeck == null)
            {
                // 덱 없는 옛 적: 지금 공격 주사위 수 × 눈 평균(Scale은 6으로 나누어 떨어진다).
                var faces = battle.Enemy.AttackFaces;
                return battle.CurrentAttackDiceCount * faces.Aggregate(BigInteger.Zero, (sum, face) => sum + face) * (CardExpectation.Scale / faces.Count);
            }

            var diceFaces = battle.EnemyDiceFaces;
            string key = string.Join("/", diceFaces.Select(die => string.Join(",", die)));
            BigInteger total = BigInteger.Zero;
            foreach (var card in battle.EnemyForecast)
            {
                if (!enemyHits.TryGetValue((key, card.Id), out var hit))
                {
                    var dice = diceFaces.Select(die => new SixSidedDie(die)).ToArray();
                    hit = CardExpectation.Measure(card, dice, BigInteger.Zero).Damage;
                    enemyHits.Add((key, card.Id), hit);
                }

                total += hit;
            }

            return total;
        }

        private bool IsBetter(CardDefinition candidate, CardDefinition current, BigInteger health, BigInteger cap)
        {
            bool candidateSafe = health > candidate.Cost;
            bool currentSafe = health > current.Cost;
            if (candidateSafe != currentSafe)
                return candidateSafe;

            BigInteger candidateScore = Score(candidate, cap);
            BigInteger currentScore = Score(current, cap);
            bool candidateFreeDamage = candidate.Cost == 0 && candidateScore.Sign > 0;
            bool currentFreeDamage = current.Cost == 0 && currentScore.Sign > 0;
            if (candidateFreeDamage != currentFreeDamage)
                return candidateFreeDamage;

            if (!candidateFreeDamage)
            {
                int efficiency = (candidateScore * Math.Max(current.Cost, 1))
                    .CompareTo(currentScore * Math.Max(candidate.Cost, 1));
                if (efficiency != 0)
                    return efficiency > 0;
            }

            // 점수가 같으면 기대 피해가 큰 카드, 그것도 같으면 비용이 작은 카드.
            int damage = expectations[candidate.Id].Damage.CompareTo(expectations[current.Id].Damage);
            return damage != 0 ? damage > 0 : candidate.Cost < current.Cost;
        }
    }
}
