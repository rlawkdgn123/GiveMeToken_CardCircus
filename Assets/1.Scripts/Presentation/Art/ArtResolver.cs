using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 슬롯 채우기 진입점. 화면·게임 코드는 슬롯 키만 알고 이 클래스로 내용을 받는다.
    /// 우선순위: ① 카탈로그에 등록된 실제 그림 → ② 코드 생성 임시 아트(PlaceholderArt에 등록된 생성기) → ③ 누락 표시 상자.
    /// 실제 그림으로 바꾸는 일은 카탈로그에 항목을 넣는 것으로 끝나며 이 코드는 바뀌지 않는다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ArtResolver
    {
        private static readonly Dictionary<string, Func<ArtSlot, GameObject>> Builders =
            new Dictionary<string, Func<ArtSlot, GameObject>>(StringComparer.Ordinal);

        /// <summary>
        /// 슬롯 키별 임시 생성기 등록(슬롯별 한 곳). 같은 키를 두 번 등록하면 예외 — 중복 키는 허용하지 않는다(A-1).
        /// 생성기는 슬롯 부모를 받아 내용 루트 GameObject를 만들어 돌려준다(부모 지정은 Resolver가 한다).
        /// </summary>
        public static void RegisterPlaceholder(string key, Func<ArtSlot, GameObject> builder)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("슬롯 키가 비어 있다.", nameof(key));
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (!ArtSlotKeys.IsKnown(key)) throw new ArgumentException($"정의되지 않은 슬롯 키 '{key}'.", nameof(key));
            if (Builders.ContainsKey(key)) throw new InvalidOperationException($"슬롯 '{key}'의 임시 생성기가 이미 등록되어 있다.");
            Builders.Add(key, builder);
        }

        /// <summary>이미 등록된 키는 건너뛰고 없을 때만 등록한다(화면 진입점이 여러 번 불려도 안전).</summary>
        public static void RegisterPlaceholderIfAbsent(string key, Func<ArtSlot, GameObject> builder)
        {
            if (!Builders.ContainsKey(key)) RegisterPlaceholder(key, builder);
        }

        public static bool HasPlaceholder(string key) => Builders.ContainsKey(key);

        /// <summary>슬롯을 채운다. 반환값은 채운 방식.</summary>
        public static ArtFillKind Fill(ArtSlot slot, ArtSlotCatalog catalog = null)
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));
            var key = slot.Key;

            if (catalog != null && catalog.TryGet(key, out var entry))
            {
                var authored = BuildAuthored(entry);
                if (authored != null)
                {
                    slot.SetContent(authored, ArtFillKind.Authored);
                    return ArtFillKind.Authored;
                }
            }

            if (Builders.TryGetValue(key, out var builder))
            {
                var placeholder = builder(slot);
                if (placeholder != null)
                {
                    slot.SetContent(placeholder, ArtFillKind.Placeholder);
                    return ArtFillKind.Placeholder;
                }
            }

            slot.SetContent(BuildMissing(slot), ArtFillKind.Missing);
            return ArtFillKind.Missing;
        }

        /// <summary>새 슬롯 오브젝트를 만들어 키를 묶고 바로 채운다.</summary>
        public static ArtSlot CreateSlot(Transform parent, string key, ArtSlotCatalog catalog = null,
            Vector3 localPosition = default)
        {
            var go = new GameObject($"Slot[{key}]");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var slot = go.AddComponent<ArtSlot>();
            slot.Bind(key);
            Fill(slot, catalog);
            return slot;
        }

        private static GameObject BuildAuthored(ArtSlotCatalog.Entry entry)
        {
            if (entry.prefab != null) return UnityEngine.Object.Instantiate(entry.prefab);
            if (entry.sprite == null) return null;

            var go = new GameObject("AuthoredSprite");
            go.AddComponent<SpriteRenderer>().sprite = entry.sprite;
            return go;
        }

        private static GameObject BuildMissing(ArtSlot slot)
        {
            // 누락은 눈에 띄는 자홍 상자와 키 글자로 표시한다(배포용 색이 아니라 개발 중 확인용).
            var root = PrimitiveFactory.Empty(slot.transform, "Missing");
            PrimitiveFactory.Quad(root.transform, "Box", new Vector2(1f, 1f),
                MaterialLibrary.Unlit(new Color32(0xC0, 0x20, 0xC0, 0xFF)));
            PrimitiveFactory.Text(root.transform, "Label", slot.Key, 2f, Color.white, new Vector3(0f, 0f, -0.01f), true);
            return root;
        }
    }
}
