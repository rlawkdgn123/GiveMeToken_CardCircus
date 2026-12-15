using BigInteger = System.Numerics.BigInteger;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 실제 값을 그대로 보이는 숫자 텍스트(주사위 면, 체력, 가격 등).
    /// BigInteger를 문자열로만 바꾸고, 글자 크기는 DiceFaceSizing 규칙에 따라 정한다.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class BigNumberText : MonoBehaviour
    {
        private TMP_Text label;

        public TMP_Text Label => label != null ? label : (label = GetComponent<TMP_Text>());

        /// <summary>마지막으로 표시한 값이 읽기 어려운 크기인지(보조 표시 필요 신호).</summary>
        public bool NeedsAssistiveDisplay { get; private set; }

        /// <summary>faceHeight: 글자가 놓일 면의 높이를 TMP 글꼴 크기 단위로(월드 단위 높이 × 10, 월드 텍스트 기준).</summary>
        public void Show(BigInteger value, float faceHeight, Color color, bool bold = true, float maxWidth = 0f)
        {
            var text = BigNumberFormat.ToText(value);
            var ratio = DiceFaceSizing.HeightRatio(text.Length);
            NeedsAssistiveDisplay = ratio < DiceFaceSizing.MinReadableRatio;

            var l = Label;
            l.enableAutoSizing = false;
            l.textWrappingMode = TextWrappingModes.NoWrap;
            l.overflowMode = TextOverflowModes.Overflow;
            l.alignment = TextAlignmentOptions.Center;
            l.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            l.fontSize = faceHeight * ratio;
            l.color = color;
            l.text = text;
            if (maxWidth <= 0f) return;

            var width = l.GetPreferredValues(text).x;
            if (width > maxWidth) l.fontSize *= maxWidth / width;
            NeedsAssistiveDisplay |= text.Length >= 4 || l.fontSize < faceHeight * DiceFaceSizing.MinReadableRatio;
        }
    }
}
