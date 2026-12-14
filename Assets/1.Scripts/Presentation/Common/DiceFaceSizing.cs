using System;
using System.Numerics;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 주사위 면 숫자 글자 크기 규칙(ART_BIBLE §6.3, A-2 합의). 순수 계산이라 Unity 없이 검증할 수 있다.
    /// 1~2자 = 면 높이의 55 %, 3자 = 42 %, 4자 이상은 글자 폭이 안쪽 여백에 들어갈 때까지 줄인다.
    /// 값을 줄여 쓰지 않는다. 글자가 너무 작아지면 보조 표시가 필요하다는 신호만 낸다.
    /// </summary>
    public static class DiceFaceSizing
    {
        public const float OneOrTwoCharRatio = 0.55f;
        public const float ThreeCharRatio = 0.42f;
        /// <summary>면 폭 대비 숫자가 차지해도 되는 안쪽 폭.</summary>
        public const float InnerWidthRatio = 0.84f;
        /// <summary>숫자 한 글자의 평균 가로 진행폭(em 대비). 글꼴을 정하면 맞춘다.</summary>
        public const float DigitAdvanceEm = 0.6f;
        /// <summary>이보다 작으면 면 위 숫자만으로는 읽기 어렵다(툴팁 등 보조 표시 필요).</summary>
        public const float MinReadableRatio = 0.2f;

        /// <summary>글자 수(부호 포함)에 대한 면 높이 대비 글자 높이 비율.</summary>
        public static float HeightRatio(int charCount)
        {
            if (charCount <= 0) throw new ArgumentOutOfRangeException(nameof(charCount));
            if (charCount <= 2) return OneOrTwoCharRatio;
            var fit = InnerWidthRatio / (charCount * DigitAdvanceEm);
            return Math.Min(ThreeCharRatio, fit);
        }

        public static float HeightRatio(BigInteger value) =>
            HeightRatio(BigNumberFormat.ToText(value).Length);

        public static bool NeedsAssistiveDisplay(BigInteger value) => HeightRatio(value) < MinReadableRatio;
    }
}
