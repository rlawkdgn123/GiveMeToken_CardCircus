using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Localization.Settings;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 화면 문자열 조회 어댑터. 기본으로 현재 언어의 UI 표를 읽는다.
    /// SetResolver로 별도 문구 공급자를 연결할 수 있다.
    /// 키 이름은 「화면.요소」 점 표기 소문자(예: battle.card.damage).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class UiText
    {
        private static Func<string, string> resolver;

        public static void SetResolver(Func<string, string> value) => resolver = value;

        public static string Get(string key, string fallback)
        {
            var value = resolver != null
                ? resolver(key)
                : LocalizationSettings.StringDatabase.GetTable("UI")?.GetEntry(key)?.LocalizedValue;
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        /// <summary>{0} 자리 표시자가 있는 문구에 값을 채운다.</summary>
        public static string Format(string key, string fallback, params object[] args) =>
            string.Format(Get(key, fallback), args);
    }
}
