using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>
    /// 카드 정의(N33 누적 방식, CARD_SET_1 1절·3절). 카드는 1~k번 주사위만 순서대로 굴리고
    /// 주사위마다 단계(<see cref="Steps"/>)를 처리한다. 단계가 없는 카드는 효과가 구현되지 않은 카드다.
    /// </summary>
    public sealed class CardDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public int Cost { get; }
        public string ArtKey { get; }

        /// <summary>주사위별 단계. i번째 단계는 (i+1)번 주사위다. 길이가 카드의 주사위 수 k다.</summary>
        public IReadOnlyList<CardStep> Steps { get; }

        /// <summary>카드가 굴리는 주사위 수 k(1~4). 효과가 없는 카드는 0.</summary>
        public int DiceCount => Steps.Count;

        public bool HasEffect => Steps.Count > 0;

        /// <summary>단계 순서대로 펼친 규칙(규칙의 출처는 그 단계의 주사위).</summary>
        public IReadOnlyList<CardDiceRule> DiceRules { get; }

        /// <summary>
        /// 표시 호환 요약(N33 이전 이름 유지): 타격 주사위 번호와 공통 배율. 계산에는 쓰지 않는다(<see cref="Steps"/> 사용).
        /// 타격이 없거나 타격마다 배율이 다르면 null이다.
        /// </summary>
        public CardDamageDefinition Damage { get; }

        /// <summary>효과가 없는(미구현) 카드.</summary>
        public CardDefinition(string id, int cost, string artKey = null)
            : this(id, cost, Array.Empty<CardStep>(), artKey)
        {
        }

        public CardDefinition(string id, int cost, IEnumerable<CardStep> steps, string artKey = null, string name = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A card ID is required.", nameof(id));
            if (cost < 0)
                throw new ArgumentOutOfRangeException(nameof(cost));

            var list = new List<CardStep>(steps ?? throw new ArgumentNullException(nameof(steps)));
            if (list.Count > CardEvaluator.DiceCount)
                throw new ArgumentException("A card cannot use more than four dice.", nameof(steps));
            for (int index = 0; index < list.Count; index++)
            {
                if (list[index] == null)
                    throw new ArgumentException("A card cannot contain a missing step.", nameof(steps));
                if (list[index].Die != index + 1)
                    throw new ArgumentException("Card steps must cover dice 1 to k in order.", nameof(steps));
            }

            Id = id;
            Name = string.IsNullOrWhiteSpace(name) ? id : name;
            Cost = cost;
            ArtKey = artKey;
            Steps = list.AsReadOnly();
            DiceRules = list.SelectMany(step => step.Rules).ToList().AsReadOnly();
            Damage = CardDamageDefinition.Summarize(list);
        }
    }

    /// <summary>한 주사위의 단계: 굴림 → 예약 보정 → 이 주사위가 출처인 규칙(순서대로) → 타격(있으면).</summary>
    public sealed class CardStep
    {
        /// <summary>주사위 번호(1부터).</summary>
        public int Die { get; }

        public IReadOnlyList<CardDiceRule> Rules { get; }

        /// <summary>타격. null이면 굴리고 보정만 하는 준비 주사위다.</summary>
        public CardHit Hit { get; }

        public CardStep(int die, IEnumerable<CardDiceRule> rules = null, CardHit hit = null)
        {
            if (die < 1 || die > CardEvaluator.DiceCount)
                throw new ArgumentOutOfRangeException(nameof(die));

            var list = new List<CardDiceRule>(rules ?? Array.Empty<CardDiceRule>());
            if (list.Exists(rule => rule == null))
                throw new ArgumentException("A card step cannot contain a missing rule.", nameof(rules));
            if (list.Exists(rule => rule.SourceDie != die))
                throw new ArgumentException("A step rule must use the step die as its source.", nameof(rules));

            Die = die;
            Rules = list.AsReadOnly();
            Hit = hit;
        }
    }

    /// <summary>타격 배율. 피해 = floor(보정된 눈 × Numerator / Denominator). 타격마다 내림한다(T72).</summary>
    public sealed class CardHit
    {
        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        public CardHit(BigInteger numerator, BigInteger denominator)
        {
            if (numerator.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(numerator));
            if (denominator.Sign <= 0)
                throw new ArgumentOutOfRangeException(nameof(denominator));

            var divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
            if (divisor.IsZero)
                divisor = BigInteger.One;
            Numerator = numerator / divisor;
            Denominator = denominator / divisor;
        }

        public static CardHit Full => new CardHit(1, 1);

        /// <summary>눈은 0 이상이므로 정수 나눗셈이 내림과 같다.</summary>
        public BigInteger Apply(BigInteger face) => face * Numerator / Denominator;
    }

    /// <summary>
    /// 표시 호환 요약(N33 이전 API). 타격 주사위 번호(단계 순서)와 모든 타격에 공통인 배율이다.
    /// 피해 계산은 <see cref="CardEvaluator"/>가 단계별로 한다.
    /// </summary>
    public sealed class CardDamageDefinition
    {
        public IReadOnlyList<int> Dice { get; }
        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        private CardDamageDefinition(IReadOnlyList<int> dice, BigInteger numerator, BigInteger denominator)
        {
            Dice = dice;
            Numerator = numerator;
            Denominator = denominator;
        }

        internal static CardDamageDefinition Summarize(IReadOnlyList<CardStep> steps)
        {
            var hits = steps.Where(step => step.Hit != null).ToList();
            if (hits.Count == 0)
                return null;

            var first = hits[0].Hit;
            if (hits.Any(step => step.Hit.Numerator != first.Numerator || step.Hit.Denominator != first.Denominator))
                return null;

            return new CardDamageDefinition(hits.Select(step => step.Die).ToList().AsReadOnly(),
                first.Numerator, first.Denominator);
        }
    }
}
