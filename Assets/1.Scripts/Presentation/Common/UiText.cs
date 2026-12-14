using System;
using Unity.Scripting.LifecycleManagement;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 화면 문자열 조회 어댑터. 화면 코드는 키와 기본 문구(fallback)만 넘기고, 실제 문자열 표(한국어·영어)는
    /// 앱 진입점이 SetResolver로 연결한다. 연결 전에는 기본 문구가 나온다(임시 화면 확인용).
    /// 키 이름은 「화면.요소」 점 표기 소문자(예: battle.card.damage).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class UiText
    {
        private static Func<string, string> resolver;

        public static void SetResolver(Func<string, string> value) => resolver = value;

        public static string Get(string key, string fallback)
        {
            var value = resolver?.Invoke(key);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        /// <summary>{0} 자리 표시자가 있는 문구에 값을 채운다.</summary>
        public static string Format(string key, string fallback, params object[] args) =>
            string.Format(Get(key, fallback), args);
    }
}
