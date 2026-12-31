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
            card == null ? string.Empty : card.DraftName ?? UiText.Get($"card.{card.Id}.name", card.Name);

        public string Describe(CardDefinition card, BigInteger baseCardFaceBonus = default)
        {
            if (card == null) return string.Empty;
            if (card.DraftText != null) return card.DraftText;
            if (card.IsBasic && card.DraftName != null) return DescribeDamage(card) +
                (baseCardFaceBonus > 0 ? $" (눈 +{baseCardFaceBonus})" : "");

            var key = EffectTextKey(card.Id);
            if (card.IsBasic && baseCardFaceBonus > 0)
            {
                var text = UiText.Get(key + ".bonus", card.Dice[0].Kind == CardDieKind.Guard
                    ? "1번 주사위의 눈 + {bonus}만큼 방어도."
                    : "1번 주사위의 눈 + {bonus}만큼 피해.");
                return text.Replace("{bonus}", BigNumberFormat.ToText(baseCardFaceBonus));
            }

            var effect = UiText.Get(key, string.Empty);
            return string.IsNullOrEmpty(effect) ? DescribeDamage(card) : effect;
        }

        private static string DescribeDamage(CardDefinition card)
        {
            // 문구 키가 없는 카드의 대체 문구: 공 주사위 번호는 피해, 수 주사위 번호는 방어도(T105: 모든 주사위가 하나를 낸다).
            var damage = DiceNumbers(card, CardDieKind.Attack);
            var block = DiceNumbers(card, CardDieKind.Guard);
            var text = new StringBuilder();
            if (damage.Length > 0)
                text.Append(UiText.Format("battle.card.damage", "피해: {0}번 주사위 눈", damage));
            if (block.Length > 0)
            {
                if (text.Length > 0) text.Append(' ');
                text.Append(UiText.Format("battle.card.block", "방어도: {0}번 주사위 눈", block));
            }

            return text.ToString();
        }

        private static string DiceNumbers(CardDefinition card, CardDieKind kind)
        {
            var dice = new StringBuilder();
            foreach (var die in card.Dice)
            {
                if (die.Kind != kind) continue;
                if (dice.Length > 0) dice.Append('+');
                dice.Append(die.Number);
            }

            return dice.ToString();
        }
    }
}
