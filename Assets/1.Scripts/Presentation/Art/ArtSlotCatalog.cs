using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 슬롯 키 → 실제 그림 대응표. 비어 있으면 모든 슬롯이 코드 생성 임시 아트로 채워진다.
    /// 실제 그림으로 바꿀 때는 이 표의 항목만 추가·교체하고 로직·프리팹 구조는 건드리지 않는다.
    /// 에셋 위치: Assets/3.Resources/Art/ArtSlotCatalog.asset (A-1), 씬 진입점이 참조를 연결한다.
    /// </summary>
    [CreateAssetMenu(fileName = "ArtSlotCatalog", menuName = "CardCircus/Art Slot Catalog")]
    public sealed class ArtSlotCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string key;
            [Tooltip("실제 그림 프리팹. 슬롯 자식으로 생성된다.")] public GameObject prefab;
            [Tooltip("프리팹이 없을 때 쓰는 스프라이트(쿼드에 붙인다).")] public Sprite sprite;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        [Header("임시 아트 셰이더 (플레이어 빌드 스트리핑 방지)")]
        [Tooltip("Universal Render Pipeline/Lit. 에셋에 직접 참조를 걸어 두면 빌드에 포함된다.")]
        [SerializeField] private Shader litShader;
        [Tooltip("Universal Render Pipeline/Unlit.")]
        [SerializeField] private Shader unlitShader;

        public IReadOnlyList<Entry> Entries => entries;
        public Shader LitShader => litShader;
        public Shader UnlitShader => unlitShader;

        /// <summary>키 조회. 대소문자를 구분한다. 프리팹과 스프라이트가 모두 비어 있으면 등록되지 않은 것으로 본다.</summary>
        public bool TryGet(string key, out Entry entry)
        {
            foreach (var candidate in entries)
            {
                if (candidate != null && candidate.key == key && (candidate.prefab != null || candidate.sprite != null))
                {
                    entry = candidate;
                    return true;
                }
            }

            entry = null;
            return false;
        }

        /// <summary>중복 키, 빈 키, 정의되지 않은 키를 찾아 메시지로 돌려준다(빈 목록 = 문제 없음).</summary>
        public IReadOnlyList<string> Validate()
        {
            var problems = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.key))
                {
                    problems.Add($"Entry {i}: 키가 비어 있다.");
                    continue;
                }

                if (!seen.Add(entry.key)) problems.Add($"Entry {i}: 중복 키 '{entry.key}'.");
                if (!ArtSlotKeys.IsKnown(entry.key)) problems.Add($"Entry {i}: 정의되지 않은 키 '{entry.key}'.");
                if (entry.prefab == null && entry.sprite == null) problems.Add($"Entry {i}: '{entry.key}'에 그림이 없다.");
            }

            return problems;
        }
    }
}
