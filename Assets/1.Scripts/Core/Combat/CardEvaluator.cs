using System;
using System.Collections.Generic;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>한 타격의 결과. 타격은 단계 순서대로 기록된다.</summary>
    public readonly struct CardHitResult
    {
        /// <summary>타격한 주사위 번호(1부터).</summary>
        public int DieNumber { get; }

        /// <summary>예약 보정과 규칙을 적용한 뒤의 눈.</summary>
        public BigInteger Face { get; }

        /// <summary>floor(Face × 배율)에 보스 강화(기본 카드, T7)를 더한 피해.</summary>
        public BigInteger Damage { get; }

        internal CardHitResult(int dieNumber, BigInteger face, BigInteger damage)
        {
            DieNumber = dieNumber;
            Face = face;
            Damage = damage;
        }
    }

    public sealed class CardEvaluation
    {
        /// <summary>굴린 순서대로의 눈. 실제로 굴린 주사위만 담는다(길이 1~k).</summary>
        public IReadOnlyList<BigInteger> RawRolls { get; }

        /// <summary>RawRolls와 같은 길이. 예약 보정과 규칙을 적용한 뒤의 눈.</summary>
        public IReadOnlyList<BigInteger> AdjustedRolls { get; }

        public IReadOnlyList<CardHitResult> Hits { get; }

        /// <summary>타격 피해의 합.</summary>
        public BigInteger Damage { get; }

        /// <summary>적이 죽어 남은 주사위를 굴리지 않고 끝났는지.</summary>
        public bool StoppedEarly { get; }

        internal CardEvaluation(List<BigInteger> rawRolls, List<BigInteger> adjustedRolls, List<CardHitResult> hits,
            BigInteger damage, bool stoppedEarly)
        {
            RawRolls = rawRolls.AsReadOnly();
            AdjustedRolls = adjustedRolls.AsReadOnly();
            Hits = hits.AsReadOnly();
            Damage = damage;
            StoppedEarly = stoppedEarly;
        }
    }

    /// <summary>
    /// 카드 누적 처리(N33, CARD_SET_1 1절, T72). 1번부터 k번 주사위까지 하나씩:
    /// 굴림 → 쌓인 예약 보정(쌓인 순서) → 이 주사위가 출처인 규칙(표 순서, 자신은 즉시·뒤 주사위는 예약, k 밖은 무시)
    /// → 타격이 있으면 floor(보정된 눈 × 배율)를 바로 적용. 적이 죽으면 남은 주사위는 굴리지 않는다.
    /// </summary>
    public static class CardEvaluator
    {
        public const int DiceCount = 4;

        /// <summary>
        /// 적 없이 카드 한 장을 끝까지 계산한다(검증·기대값용). rawRolls 길이는 카드의 주사위 수 k와 같아야 한다.
        /// hitBonus는 타격마다 더한다(기본 카드의 보스 강화).
        /// </summary>
        public static CardEvaluation Evaluate(CardDefinition card, IReadOnlyList<BigInteger> rawRolls,
            BigInteger hitBonus = default)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));
            if (rawRolls == null)
                throw new ArgumentNullException(nameof(rawRolls));
            if (rawRolls.Count != card.DiceCount)
                throw new ArgumentException($"Card '{card.Id}' needs exactly {card.DiceCount} die rolls.", nameof(rawRolls));

            return Resolve(card, index => rawRolls[index], hitBonus, null);
        }

        /// <summary>
        /// 실제 전투용. roll(i)는 i번(0부터) 주사위를 그 차례에 굴린다. applyHit(피해)는 타격을 바로 적용하고
        /// 카드를 계속할지(적이 살아 있는지)를 돌려준다. false면 남은 주사위를 굴리지 않는다.
        /// </summary>
        internal static CardEvaluation Resolve(CardDefinition card, Func<int, BigInteger> roll, BigInteger hitBonus,
            Func<BigInteger, bool> applyHit)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));
            if (!card.HasEffect)
                throw new NotSupportedException($"Card '{card.Id}' has no implemented effect.");
            if (hitBonus.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(hitBonus));

            int diceCount = card.DiceCount;
            var rawRolls = new List<BigInteger>(diceCount);
            var adjustedRolls = new List<BigInteger>(diceCount);
            var hits = new List<CardHitResult>(diceCount);
            var pending = new List<CardDiceRule>[diceCount];
            BigInteger total = BigInteger.Zero;
            bool stoppedEarly = false;

            for (int index = 0; index < diceCount; index++)
            {
                BigInteger face = roll(index);
                if (face.Sign < 0)
                    throw new ArgumentOutOfRangeException(nameof(roll), "A die roll cannot be negative.");

                rawRolls.Add(face);
                if (pending[index] != null)
                {
                    foreach (var rule in pending[index])
                        face = rule.Apply(face);
                }

                var step = card.Steps[index];
                foreach (var rule in step.Rules)
                {
                    if (!rule.Matches(face))
                        continue;

                    var (start, end) = rule.Target.GetRange(index, diceCount);
                    for (int target = start; target < end; target++)
                    {
                        if (target == index)
                            face = rule.Apply(face);
                        else
                            (pending[target] ??= new List<CardDiceRule>()).Add(rule);
                    }
                }

                adjustedRolls.Add(face);
                if (step.Hit == null)
                    continue;

                BigInteger damage = step.Hit.Apply(face) + hitBonus;
                hits.Add(new CardHitResult(step.Die, face, damage));
                total += damage;
                if (applyHit != null && !applyHit(damage))
                {
                    stoppedEarly = index < diceCount - 1;
                    break;
                }
            }

            return new CardEvaluation(rawRolls, adjustedRolls, hits, total, stoppedEarly);
        }
    }
}
