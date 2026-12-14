using System.Numerics;
using System.Text;
using Game.Core.Combat;
using Game.Presentation.Common;

namespace Game.Presentation.Battle
{
    /// <summary>카드 문구 공급자. 카드 데이터가 아닌 쪽(문자열 표)에서 문구를 받는 구현으로 바꿔 끼울 수 있다.</summary>
    public interface ICardTextSource
    {
        string Describe(CardDefinition card);
    }

    /// <summary>
    /// 카드 문구 = 효과 문장 + 피해 계산식 줄.
    /// 효과 문장은 규칙 데이터로 조립하지 않고 문자열 표 키 card.{id}.text 로 조회한다(문안은 기획이 한국어·영어로 쓰고
    /// 프로그래밍이 표에 넣는다). 표에 키가 없으면 효과 문장 줄은 비워 둔다.
    /// 피해 계산식 줄은 카드의 규칙 값(주사위 번호, 배율)을 그대로 쓴다(화면 숫자 = 실제 계산).
    /// </summary>
    public sealed class DefaultCardTextSource : ICardTextSource
    {
        /// <summary>효과 문장 키. 예: N1 → card.N1.text (키 이름은 프로그래밍과 확정).</summary>
        public static string EffectTextKey(string cardId) => "card." + cardId + ".text";

        public string Describe(CardDefinition card)
        {
            if (card == null) return string.Empty;

            var effect = UiText.Get(EffectTextKey(card.Id), string.Empty);
            var damage = DescribeDamage(card);
            if (string.IsNullOrEmpty(effect)) return damage;
            return string.IsNullOrEmpty(damage) ? effect : effect + "\n" + damage;
        }

        private static string DescribeDamage(CardDefinition card)
        {
            if (card.Damage == null) return string.Empty;

            var dice = new StringBuilder();
            for (var i = 0; i < card.Damage.Dice.Count; i++)
            {
                if (i > 0) dice.Append('+');
                dice.Append(card.Damage.Dice[i]);
            }

            var diceText = dice.ToString();
            var isOne = card.Damage.Numerator == BigInteger.One && card.Damage.Denominator == BigInteger.One;
            if (isOne)
            {
                return UiText.Format("battle.card.damage", "피해: {0}번 주사위 눈", diceText);
            }

            var factor = BigNumberFormat.Factor(card.Damage.Numerator, card.Damage.Denominator);
            // 소수 결과는 내림한다(규칙 T29). 표기에도 그대로 밝힌다.
            return UiText.Format("battle.card.damageFactor", "피해: {0}번 주사위 눈의 합 ×{1} (내림)", diceText, factor);
        }
    }
}
