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
        private readonly Dictionary<string, BigInteger> scores = new Dictionary<string, BigInteger>(StringComparer.Ordinal);

        /// <summary>덱에 피해를 줄 수 있는 카드(기대 피해 > 0)가 하나라도 있는가. 없으면 전투는 교착으로 처리한다.</summary>
        public bool CanDamage { get; }

        public CombatBenchmarkPolicy(CombatData balance, CombatBuildSnapshot snapshot, BigInteger baseBonus)
        {
            if (balance.BattleSetup == null || snapshot.Deck.Count < balance.BattleSetup.OpeningHandCount)
                throw new ArgumentException("The benchmark snapshot must fill the opening hand.", nameof(snapshot));

            // 카드 id로 점수를 찾는다(전투가 같은 카드의 다른 인스턴스를 쓸 수 있다).
            // 기획 T116 결정(임의 결정, 결정 로그 참조): 카드 점수는 (피해 + 방어도) 기대값 1:1 합산이다.
            // 카드 점수 = 평가기로 정확히 계산한 기대 (피해 + 방어도)(1:1, CARD_SET_1 3절 V). 카드 전 방어도·상대 방어도 0, 적 인력 무한.
            // 적의 남은 인력에 따른 조기 종료는 고려하지 않는다(카드 한 장의 기대값 순위용). 기본 카드는 보스 강화(baseBonus)가 붙는다.
            foreach (var card in snapshot.Deck)
            {
                if (scores.ContainsKey(card.Id))
                    continue;

                var expected = CardExpectation.Measure(card, snapshot.Dice, baseBonus);
                scores.Add(card.Id, expected.Value);
                CanDamage |= expected.Damage.Sign > 0;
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

            BigInteger candidateDamage = scores[candidate.Id];
            BigInteger currentDamage = scores[current.Id];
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
    }
}
