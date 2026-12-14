using System;

namespace Game.Presentation.Common
{
    /// <summary>트윈 보간 함수 모음. 입력과 출력은 0~1(OutBack은 잠깐 1을 넘는다).</summary>
    public static class Ease
    {
        public static float Linear(float t) => Clamp01(t);

        public static float OutCubic(float t)
        {
            t = Clamp01(t);
            var u = 1f - t;
            return 1f - u * u * u;
        }

        public static float InOutCubic(float t)
        {
            t = Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - (float)Math.Pow(-2f * t + 2f, 3) / 2f;
        }

        /// <summary>목표를 살짝 넘어갔다 돌아오는 반동(착지 느낌).</summary>
        public static float OutBack(float t)
        {
            t = Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            var u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static float Clamp01(float t) => t < 0f ? 0f : (t > 1f ? 1f : t);
    }
}
