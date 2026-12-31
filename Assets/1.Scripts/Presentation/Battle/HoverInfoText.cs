using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 호버 정보 문구(ART_BIBLE §6.14.5, T127). 카드·적의 값을 코어(카드 정의·BattleState)에서 읽어 TMP 리치 텍스트 한 덩어리로 만든다.
    /// 숫자는 계산하지 않고 코어 값 그대로 적는다. 예고 밖 적 덱 순서와 내 드로우 더미 순서는 읽지 않는다(예고 목록 EnemyForecast만).
    /// 머리말·줄 문구는 문자열 표 키(battle.hover.* 신설 키, 기존 battle.enemy.*·battle.card.* 재사용). 문구 없으면 한국어 기본값.
    /// </summary>
    public static class HoverInfoText
    {
        private static readonly string HeadColor = Hex(ArtPalette.Mustard);
        private static readonly string StrongColor = Hex(ArtPalette.Candle);

        /// <summary>
        /// 카드 호버. grade가 null이면 적 덱 카드(예고 카드)라 비용·등급 줄을 쓰지 않는다(적은 비용을 내지 않고 상점 등급이 없다).
        /// effect는 카드 문구 공급자의 효과 문구 전문(`card.{id}.text`, 기본 카드 보너스면 `.text.bonus`).
        /// </summary>
        public static string Card(CardDefinition card, string effect, CardGrade? grade, int? payableCost = null)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            var text = new StringBuilder();
            text.Append("<b><size=120%>").Append(DefaultCardTextSource.GetName(card)).Append("</size></b>");

            if (grade.HasValue)
            {
                text.Append('\n').Append(Head("battle.hover.cost", "비용")).Append(' ').Append(BigNumberFormat.ToText(payableCost ?? card.Cost));
                if (payableCost.HasValue && payableCost.Value != card.Cost)
                    text.Append(" (기본 ").Append(card.Cost).Append(')');
                text.Append("   ").Append(Head("battle.hover.grade", "등급")).Append(' ').Append(card.DraftRarity ?? GradeName(grade.Value));
            }

            text.Append('\n').Append(Head("battle.hover.dice", "주사위"));
            foreach (var die in card.Dice) text.Append('\n').Append(DieLine(die));

            if (!string.IsNullOrEmpty(effect)) text.Append("\n\n").Append(effect);
            return text.ToString();
        }

        public static string Conditions(BattleState battle, bool player)
        {
            var state = player ? battle.Self : battle.Foe;
            var parts = new List<string>();
            void Add(string name, int value)
            {
                if (value > 0) parts.Add($"{name} {value}");
            }

            Add("기세", state.Momentum);
            Add("예열", state.Warmup);
            Add("약화", state.Weak);
            Add("절약", state.Saving);
            Add("과소비", state.Excess);
            Add("행운", state.Luck);
            Add("불운", state.Unluck);
            Add("방벽", state.Barrier);
            Add("반격", state.Counter);
            Add("출혈", state.Bleed);
            Add("깊은 상처", state.Wound);
            Add("저주", state.Curse);
            if (state.Sealed != 0)
                parts.Add("봉인 " + string.Join("·", Enumerable.Range(1, 4)
                    .Where(i => (state.Sealed & (1 << (i - 1))) != 0)) + "번");
            if (parts.Count == 0) return string.Empty;
            return "\n<color=" + HeadColor + ">" + (player ? "나" : "상대") + "</color>  " + string.Join(" · ", parts);
        }

        /// <summary>적 호버: 이름, 인력, 방어도, 행동까지 남은 장수(·다음 채움), 주사위 면, 보스 단계, 다음 행동(예고).</summary>
        public static string Enemy(BattleState battle)
        {
            if (battle == null) throw new ArgumentNullException(nameof(battle));
            var enemy = battle.Enemy;
            var text = new StringBuilder();
            text.Append("<b><size=120%>").Append(EnemyText.Name(enemy)).Append("</size></b>");

            // 인력은 0 이하를 0으로 보인다(T84, 적 정보 간판과 같음).
            var manpower = BigInteger.Max(BigInteger.Zero, battle.EnemyManpower);
            text.Append('\n').Append(Head("battle.hover.manpower", "인력")).Append(' ')
                .Append(BigNumberFormat.ToText(manpower)).Append(" / ").Append(BigNumberFormat.ToText(enemy.Manpower));
            text.Append("   ").Append(Head("battle.hover.block", "방어도")).Append(' ').Append(BigNumberFormat.ToText(battle.EnemyBlock));

            // 행동 줄: 머리말 없이 줄 전체 키(battle.enemy.count·countNext). 리필이 고정이 아닐 때만 「다음 {1}」.
            var remaining = BigNumberFormat.ToText(battle.RemainingEnemyCount);
            int? nextRefill = battle.EnemyDeck != null && !battle.EnemyDeck.IsRefillFixed ? battle.NextEnemyRefill : null;
            text.Append('\n').Append(nextRefill.HasValue
                ? UiText.Format("battle.enemy.countNext", "행동까지 {0}장 · 다음 {1}", remaining, BigNumberFormat.ToText(nextRefill.Value))
                : UiText.Format("battle.enemy.count", "행동까지 {0}장", remaining));

            var deckFaces = battle.EnemyDiceFaces;
            if (deckFaces != null)
            {
                text.Append('\n').Append(Head("battle.hover.dieFaces", "주사위 면"));
                for (var die = 0; die < deckFaces.Count; die++)
                    text.Append('\n').Append(UiText.Format("battle.enemy.dieFaces", "{0}번 {1}",
                        BigNumberFormat.ToText(die + 1), string.Join("/", deckFaces[die])));
            }
            else
            {
                // 공격 주사위 적(적 덱 없음): 현재 공격 주사위 수와 눈(보스 단계 전환 반영), 정의 값 그대로.
                text.Append('\n').Append(UiText.Format("battle.enemy.attack", "공격 주사위 {0}개 · 눈 {1}",
                    BigNumberFormat.ToText(battle.CurrentAttackDiceCount), string.Join("/", enemy.AttackFaces)));
            }

            if (enemy.BossPhase != null)
                text.Append('\n').Append(Head("battle.hover.phase", "단계")).Append(' ').Append(battle.IsBossPhaseActive ? "2" : "1");

            text.Append(Conditions(battle, false));
            var forecast = battle.EnemyForecast;
            if (forecast.Count > 0)
                text.Append('\n').Append(UiText.Format("battle.enemy.next", "다음 행동: {0}장 · {1}",
                    BigNumberFormat.ToText(forecast.Count), string.Join(", ", forecast.Select(DefaultCardTextSource.GetName))));

            return text.ToString();
        }

        // 주사위 칸 한 줄: 공 = 「피해: n번 주사위 눈」, 수 = 「방어도: n번 주사위 눈」(기존 키, 효과 문구 대체 줄과 같은 문장) + 굴림 방식.
        private static string DieLine(CardDie die)
        {
            var line = die.Kind == CardDieKind.Attack
                ? UiText.Format("battle.card.damage", "피해: {0}번 주사위 눈", BigNumberFormat.ToText(die.Number))
                : UiText.Format("battle.card.block", "방어도: {0}번 주사위 눈", BigNumberFormat.ToText(die.Number));
            switch (die.Roll.Mode)
            {
                case CardRollMode.MaxOf:
                    return line + " · " + UiText.Format("battle.card.roll.maxOf", "큰 값 {0}", BigNumberFormat.ToText(die.Roll.Count));
                case CardRollMode.MinOf:
                    return line + " · " + UiText.Format("battle.card.roll.minOf", "작은 값 {0}", BigNumberFormat.ToText(die.Roll.Count));
                default:
                    return line;
            }
        }

        private static string GradeName(CardGrade grade)
        {
            switch (grade)
            {
                case CardGrade.Strong: return "<color=" + StrongColor + ">" + UiText.Get("shop.strong", "강함") + "</color>";
                case CardGrade.Normal: return UiText.Get("battle.hover.grade.normal", "일반");
                default: return UiText.Get("battle.hover.grade.basic", "기본");
            }
        }

        private static string Head(string key, string fallback) =>
            "<color=" + HeadColor + ">" + UiText.Get(key, fallback) + "</color>";

        private static string Hex(UnityEngine.Color32 color) =>
            "#" + color.r.ToString("X2") + color.g.ToString("X2") + color.b.ToString("X2");
    }
}
