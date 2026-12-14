using System.Globalization;
using System.Numerics;
using System.Text;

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

        /// <summary>
        /// 분수 배율 표기. 기획 문구와 같은 소수(3/5 → 0.6, 1/2 → 0.5, 3/4 → 0.75, 1/1 → 1)로 정확히 적는다.
        /// 분모의 소인수가 2와 5뿐이면 항상 유한 소수이고, 그렇지 않으면(예: 1/3) 소수로 쓰면 값이 달라지므로 분수 그대로 적는다.
        /// double을 쓰지 않는다.
        /// </summary>
        public static string Factor(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero || denominator.Sign < 0) return ToText(numerator) + "/" + ToText(denominator);

            var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
            if (!gcd.IsZero)
            {
                numerator /= gcd;
                denominator /= gcd;
            }

            var rest = denominator;
            var twos = 0;
            var fives = 0;
            while (rest % 2 == 0) { rest /= 2; twos++; }
            while (rest % 5 == 0) { rest /= 5; fives++; }
            if (rest != BigInteger.One) return ToText(numerator) + "/" + ToText(denominator);

            var digits = twos > fives ? twos : fives;
            if (digits == 0) return ToText(numerator);

            var scaled = BigInteger.Abs(numerator) * BigInteger.Pow(10, digits) / denominator;
            var text = scaled.ToString(CultureInfo.InvariantCulture).PadLeft(digits + 1, '0');
            var builder = new StringBuilder();
            if (numerator.Sign < 0) builder.Append('-');
            builder.Append(text, 0, text.Length - digits).Append('.').Append(text, text.Length - digits, digits);
            return builder.ToString().TrimEnd('0').TrimEnd('.');
        }
    }
}
