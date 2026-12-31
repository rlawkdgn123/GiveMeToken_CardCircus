using System.Collections.Generic;
using System.Numerics;

namespace Game.Core.Combat
{
    /// <summary>피해 1회의 결과(<see cref="ICardSide.Damage"/>).</summary>
    public readonly struct CardDamageOutcome
    {
        private readonly bool known;
        private readonly bool stops;

        /// <summary>상대 방어도가 막은 양.</summary>
        public BigInteger Blocked { get; }

        /// <summary>인력을 깎은 막히지 않은 양.</summary>
        public BigInteger Unblocked { get; }

        /// <summary>막힌 양·막히지 않은 양이 정해졌는가. 적 편은 턴 합에 모으므로 정해지지 않는다(false).</summary>
        public bool BlockKnown => known;

        /// <summary>카드를 계속 처리하는가. 상대의 인력이 0 이하가 되면 false(남은 주사위·after·재사용 없음, N33).</summary>
        public bool Continue => !stops;

        /// <summary>막힘이 정해진 피해 결과.</summary>
        public CardDamageOutcome(BigInteger blocked, BigInteger unblocked, bool continues)
        {
            Blocked = blocked;
            Unblocked = unblocked;
            known = true;
            stops = !continues;
        }

        /// <summary>적 편: 피해만 기록하고 막힘은 미정. 카드는 항상 계속한다.</summary>
        public static CardDamageOutcome Pending => default;
    }

    /// <summary>
    /// 카드를 쓰는 편(플레이어·적)이 평가기에 주는 것(t105-boundary 1절). 6-1 처리 순서와 효과 해석은 모두
    /// <see cref="CardEvaluator"/> 안에 있고, 편마다 다른 것은 이 경계로만 들어온다.
    /// 주사위 번호는 카드의 주사위 번호와 같은 1~4(1부터)다.
    /// </summary>
    public interface ICardSide
    {
        /// <summary>die번 주사위를 한 번 굴린다(편의 난수·면). 「n번 굴려 고르기」는 평가기가 이 메서드를 n번 부른다.</summary>
        BigInteger Roll(int die);

        /// <summary>die번 주사위의 면 목록(최댓값·최솟값·면 구성 조건용). 플레이어는 현재 6면, 적은 행의 면.</summary>
        IReadOnlyList<BigInteger> Faces(int die);

        /// <summary>min 이상 max 이하 정수를 균등하게 뽑는다(10009 무작위 피해).</summary>
        int RandomInclusive(int min, int max);

        /// <summary>자기 방어도(읽기·변경). 평가기는 0 미만으로 만들지 않는다.</summary>
        BigInteger OwnBlock { get; set; }

        /// <summary>상대 방어도(읽기).</summary>
        BigInteger OpponentBlock { get; }

        /// <summary>
        /// 상대에게 피해 amount를 준다(0도 한 번의 피해). 플레이어 편은 즉시 상대 방어도 → 인력을 깎고 보스 전환 체크를 하며,
        /// 적 편은 턴 타격 합에 모으고 <see cref="CardDamageOutcome.Pending"/>을 돌려준다.
        /// </summary>
        CardDamageOutcome Damage(BigInteger amount);

        /// <summary>기본 카드(<see cref="CardDefinition.IsBasic"/>)의 해당 종류 결과에 더하는 보스 강화(T7). 적은 0.</summary>
        BigInteger BasicBonus(CardDieKind kind);
    }
}
