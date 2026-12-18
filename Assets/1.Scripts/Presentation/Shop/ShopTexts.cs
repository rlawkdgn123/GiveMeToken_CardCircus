using Game.Presentation.Common;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 화면의 개조 문구 공급자. 개조 이름·효과 문장(DiceDB)은 Core에 문장이 없어 주입받는다.
    /// 문자열 표에 문안이 들어오면 그 표를 읽는 구현으로 바꾼다. 카드 문구는 전투와 같은 ICardTextSource를 쓴다.
    /// </summary>
    public interface IShopTextSource
    {
        string ModificationName(int productId);
        string ModificationEffect(int productId);
    }

    /// <summary>
    /// 기본 공급자: 문자열 표 키 shop.mod.{번호}.name / .effect 를 조회하고 없으면 「(이름 미정)」과 빈 효과를 쓴다(ID는 화면에 노출하지 않는다).
    /// </summary>
    public sealed class DefaultShopTextSource : IShopTextSource
    {
        public string ModificationName(int productId) =>
            UiText.Get($"shop.mod.{productId}.name", ShopStrings.NameUnknown);

        public string ModificationEffect(int productId) =>
            UiText.Get($"shop.mod.{productId}.effect", string.Empty);
    }

    /// <summary>상점 화면의 고정 문구. 문자열 표(UiText) 키 shop.* 를 조회하고 없으면 기본 한국어 문구를 쓴다.</summary>
    public static class ShopStrings
    {
        public static string NameUnknown => UiText.Get("shop.mod.unknown.name", "(이름 미정)");
        public static string EffectUnknown => UiText.Get("shop.mod.unknown.effect", "(효과 미정)");
        public static string DiceRow => UiText.Get("shop.row.dice", "주사위");
        public static string CardRow => UiText.Get("shop.row.card", "카드");
        public static string Sold => UiText.Get("shop.sold", "품절");
        public static string Unavailable => UiText.Get("shop.unavailable", "구매 불가");
        public static string Exit => UiText.Get("shop.exit", "나가기");
        public static string Reroll => UiText.Get("shop.reroll", "리롤");
        public static string Strong => UiText.Get("shop.strong", "강함");
        public static string ChooseDie => UiText.Get("shop.chooseDie", "개조할 주사위를 고르세요");
        public static string ChooseFace => UiText.Get("shop.chooseFace", "개조할 면을 고르세요");
        public static string CancelHint => UiText.Get("shop.cancelHint", "우클릭·Esc: 취소");
        public static string PreviewHint => UiText.Get("shop.previewHint", "상품에 마우스를 올려 보세요");
        public static string FatalLine => UiText.Get("warning.fatal.line", "체력이 0 이하가 되어 사망합니다");
        public static string FatalConfirm => UiText.Get("warning.fatal.confirm", "사망합니다. 계속할까요?");
        public static string Continue => UiText.Get("warning.fatal.continue", "계속");
        public static string Cancel => UiText.Get("warning.fatal.cancel", "취소");
        public static string DeckView => UiText.Get("shop.deck.view", "덱 보기");
        public static string RemoveName => UiText.Get("shop.remove.name", "카드 제거");
        public static string RemoveEffect => UiText.Get("shop.remove.effect", "덱에서 카드 한 장을 없앱니다.");
        public static string Removed => UiText.Get("shop.removed", "카드를 제거했습니다.");
        public static string RemoveUsed => UiText.Get("shop.remove.used", "이번 상점에서는 이미 제거했습니다");
        public static string RemoveNoRemovableCard => UiText.Get("shop.remove.blocked.noRemovable", "제거할 수 있는 카드가 없습니다(기본 카드는 제거할 수 없음)");
        // 최소 장수는 Core 값. 값을 알 수 없으면(null) 숫자 없는 문구를 쓴다.
        public static string RemoveBlocked(int? minimumDeck) => minimumDeck.HasValue
            ? UiText.Format("shop.remove.blocked", "덱이 {0}장이라 더 제거할 수 없습니다", BigNumberFormat.ToText(minimumDeck.Value))
            : UiText.Get("shop.remove.blocked.generic", "덱이 최소 장수라 더 제거할 수 없습니다");
        public static string RemoveConfirm(string cardName) =>
            UiText.Format("shop.remove.confirm", "제거할 카드: {0}", cardName);
        public static string DeckTitle(int count) =>
            UiText.Format("deck.view.deck", "덱 {0}장", BigNumberFormat.ToText(count));
        public static string CurrentFaces => UiText.Get("shop.currentFaces", "현재 면");
        public static string AfterFaces => UiText.Get("shop.preview.afterFaces", "개조 후");
        public static string ExpectedChange => UiText.Get("shop.expectedChange", "합계 변화(기대)");
        public static string Health => UiText.Get("shop.health", "체력");
        public static string Purchased => UiText.Get("shop.purchased", "구매 완료");
        public static string Rerolled => UiText.Get("shop.rerolled", "리롤");
        public static string CannotBuy => UiText.Get("shop.cannotBuy", "구매할 수 없습니다");

        public static string DieLabel(int index) => UiText.Format("shop.dieLabel", "{0}번 주사위", index + 1);
    }
}
