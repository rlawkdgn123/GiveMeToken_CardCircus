using System.Numerics;
using System.Text;
using Game.Core.Combat;
using Game.Presentation.Common;

namespace Game.Presentation.Battle
{
    /// <summary>카드 문구 공급자. 카드 데이터가 아닌 쪽(문자열 표)에서 문구를 받는 구현으로 바꿔 끼울 수 있다.</summary>
    public interface ICardTextSource
    {
        string Describe(CardDefinition card, BigInteger baseCardFaceBonus = default);
    }

    /// <summary>
    /// 카드 문구는 이름과 피해 설명을 포함한 효과를 UI 문자열 표에서 조회한다.
    /// 효과 문구가 없는 카드의 피해 계산식은 규칙 값에서 표시한다.
    /// </summary>
    public sealed class DefaultCardTextSource : ICardTextSource
    {
        public static string EffectTextKey(string cardId) => "card." + cardId + ".text";

        public static string GetName(CardDefinition card) =>
            card == null ? string.Empty : UiText.Get($"card.{card.Id}.name", card.Name);

        public string Describe(CardDefinition card, BigInteger baseCardFaceBonus = default)
        {
            if (card == null) return string.Empty;

            var key = EffectTextKey(card.Id);
            if (card.Id == "basic" && baseCardFaceBonus > 0)
            {
                var text = UiText.Get(key + ".bonus", "1번 주사위의 눈 + {bonus}만큼 피해.");
                return text.Replace("{bonus}", BigNumberFormat.ToText(baseCardFaceBonus));
            }

            var effect = UiText.Get(key, string.Empty);
            return string.IsNullOrEmpty(effect) ? DescribeDamage(card) : effect;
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
