using Game.Presentation.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 호버 정보 오버레이(ART_BIBLE §6.14.5, N45, 결정 T127). N34 3D 규칙의 예외인 스크린 공간 캔버스 한 장이다.
    /// Soot 92% 바탕 + Mustard 2px 테두리 + Bone 글자(TMP 기본 글꼴 = 월드 텍스트와 같은 글꼴), 최대 폭 360px(1080p 기준,
    /// CanvasScaler로 화면 높이에 비례). 화면 세이프 영역(5%) 안으로 밀어 넣는다. 입력은 받지 않는다(레이캐스트 끔).
    /// 내용 문자열은 호출하는 쪽이 만든다(HoverInfoText). 이 클래스는 크기·위치만 안다. 자신이 비활성·파괴될 때 스스로 닫는다.
    /// </summary>
    public sealed class HoverInfoPanel : MonoBehaviour
    {
        /// <summary>패널이 놓일 쪽. 손패는 카드 위쪽, 예고 카드·적은 아래쪽(§6.14.5). 자리가 모자라면 반대쪽으로 넘긴다.</summary>
        public enum Side
        {
            Above,
            Below
        }

        public const float ReferenceHeight = 1080f;
        public const float MaxWidth = 360f;
        public const float BorderWidth = 2f;
        public const float Padding = 12f;
        public const float FontSize = 20f;
        public const float SafeMargin = 0.05f;
        private const float Gap = 10f;
        private const int SortingOrder = 500;

        private RectTransform panel;
        private TextMeshProUGUI text;

        internal Vector2 Size => panel.sizeDelta;
        internal void PlaceAt(float x,float y) => panel.anchoredPosition = new Vector2(x,y);
        public bool IsShown => panel != null && panel.gameObject.activeSelf;

        public static HoverInfoPanel Create(Transform parent)
        {
            var go = new GameObject("HoverInfo");
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>(); // RectTransform으로 바뀐다
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // 화면 높이에 비례
            var view = go.AddComponent<HoverInfoPanel>();
            view.Build();
            return view;
        }

        private void Build()
        {
            panel = NewRect("Panel", transform);
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.zero;
            panel.pivot = Vector2.zero;
            var border = panel.gameObject.AddComponent<Image>();
            border.color = ArtPalette.Mustard;
            border.raycastTarget = false;

            var fill = NewRect("Fill", panel);
            Stretch(fill, BorderWidth);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = ArtPalette.WithAlpha(ArtPalette.Soot, 0.92f);
            fillImage.raycastTarget = false;

            var label = NewRect("Text", panel);
            Stretch(label, Padding);
            text = label.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = FontSize;
            text.color = ArtPalette.Bone;
            text.richText = true;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            panel.gameObject.SetActive(false);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>내용을 바꿔 열고 대상 화면 사각형(픽셀, 원점 왼쪽 아래) 곁에 놓는다.</summary>
        public void Show(string richText, Rect targetScreenRect, Side preferred)
        {
            panel.gameObject.SetActive(true); // 켠 뒤에 재야 TMP가 글자 크기를 바로 준다(같은 프레임에 그려지므로 깜빡임 없음)
            text.text = richText;
            var preferredSize = text.GetPreferredValues(richText, MaxWidth - Padding * 2f, 0f);
            panel.sizeDelta = new Vector2(Mathf.Min(MaxWidth, Mathf.Ceil(preferredSize.x) + Padding * 2f),
                Mathf.Ceil(preferredSize.y) + Padding * 2f);
            Place(targetScreenRect, preferred);
        }

        /// <summary>크기는 그대로 두고 대상 곁 자리만 다시 잡는다(대상이 움직일 때).</summary>
        public void Place(Rect targetScreenRect, Side preferred)
        {
            // CanvasScaler(높이 기준)의 캔버스 단위 1 = 화면 픽셀 / scale.
            var scale = Screen.height / ReferenceHeight;
            if (scale <= 0f) return;
            var screenWidth = Screen.width / scale;
            var screenHeight = Screen.height / scale;
            var target = new Rect(targetScreenRect.x / scale, targetScreenRect.y / scale,
                targetScreenRect.width / scale, targetScreenRect.height / scale);
            var size = panel.sizeDelta;

            var left = screenWidth * SafeMargin;
            var right = screenWidth * (1f - SafeMargin);
            var bottom = screenHeight * SafeMargin;
            var top = screenHeight * (1f - SafeMargin);

            var x = Mathf.Clamp(target.center.x - size.x * 0.5f, left, Mathf.Max(left, right - size.x));
            var above = target.yMax + Gap;
            var below = target.yMin - Gap - size.y;
            var fitsAbove = above + size.y <= top;
            var fitsBelow = below >= bottom;
            float y;
            if (preferred == Side.Above) y = fitsAbove || !fitsBelow ? above : below;
            else y = fitsBelow || !fitsAbove ? below : above;
            y = Mathf.Clamp(y, bottom, Mathf.Max(bottom, top - size.y));
            panel.anchoredPosition = new Vector2(x, y);
        }

        public void Hide()
        {
            if (panel != null) panel.gameObject.SetActive(false);
        }

        // 화면이 꺼지거나 씬이 바뀔 때 반드시 닫는다(§6.14.5).
        private void OnDisable() => Hide();

        private void OnDestroy() => Hide();
    }
}
