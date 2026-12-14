using System.Globalization;
using System.Numerics;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 화면에 쓰는 큰 정수 표기. 값은 항상 BigInteger 그대로 문자열로 만들고 double을 거치지 않는다.
    /// 축약·말줄임 없음(ART_BIBLE §6.3, A-2).
    /// </summary>
    public static class BigNumberFormat
    {
        public static string ToText(BigInteger value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>증감 표시용. 양수는 +n, 음수는 -n, 0은 0.</summary>
        public static string Signed(BigInteger value) =>
            value.Sign > 0 ? "+" + ToText(value) : ToText(value);

        /// <summary>부호를 뺀 자릿수.</summary>
        public static int DigitCount(BigInteger value) =>
            BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture).Length;
    }
}
