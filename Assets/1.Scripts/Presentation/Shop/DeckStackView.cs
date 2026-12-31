using System.Collections.Generic;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 테이블 위에 쌓인 내 덱(ART_BIBLE §6.6). 카드 장수만큼 쌓이고, 올리면 맨 위 세 장이 부채처럼 들린다. 누르면 덱 목록을 연다(호출 쪽).
    /// </summary>
    internal sealed class DeckStackView : MonoBehaviour
    {
        public const float CardWidth = 1.02f;
        public const float CardHeight = CardWidth * 7f / 5f;
        private const float MaxHeight = 0.62f;
        private const int Fan = 3;

        private readonly List<Transform> cards = new List<Transform>();
        private ArtSlotCatalog catalog;
        private GameObject rim;
        private BoxCollider box;
        private float step;
        private float lift;
        private bool hovered;

        public ShopHotspot Hotspot { get; private set; }

        /// <summary>맨 위 카드 자리(제거할 카드가 떠나는 곳).</summary>
        public Vector3 TopPoint => transform.TransformPoint(Vector3.up * (cards.Count * step + 0.05f));

        public static DeckStackView Create(Transform parent, ArtSlotCatalog catalog, Vector3 position)
        {
            var go = PrimitiveFactory.Empty(parent, "DeckStack", position);
            var view = go.AddComponent<DeckStackView>();
            view.catalog = catalog;
            view.rim = PrimitiveFactory.Cube(go.transform, "HoverRim", new Vector3(CardWidth + 0.24f, 0.03f, CardHeight + 0.24f),
                MaterialLibrary.Unlit(ArtPalette.Candle), new Vector3(0f, 0.015f, 0f));
            view.rim.SetActive(false);
            // 낮은 받침: 다른 진열품과 섞이지 않게 덱 자리를 표시한다.
            PrimitiveFactory.Cube(go.transform, "Tray", new Vector3(CardWidth + 0.14f, 0.05f, CardHeight + 0.14f),
                MaterialLibrary.Lit(ArtPalette.Rail, 0.25f), new Vector3(0f, 0.025f, 0f));
            var hit = PrimitiveFactory.Empty(go.transform, "DeckHit");
            view.box = hit.AddComponent<BoxCollider>();
            view.Hotspot = hit.AddComponent<ShopHotspot>();
            return view;
        }

        public void SetCount(int count)
        {
            if (cards.Count == count) return;
            foreach (var card in cards) Destroy(card.gameObject);
            cards.Clear();
            step = count > 0 ? Mathf.Min(0.036f, MaxHeight / count) : 0f;
            var edge = MaterialLibrary.Lit(ArtPalette.Bone, 0.1f);
            var edgeDark = MaterialLibrary.Lit(ArtPalette.BoneDim, 0.1f);
            for (var i = 0; i < count; i++)
            {
                var card = PrimitiveFactory.Empty(transform, $"Card{i}").transform;
                PrimitiveFactory.Cube(card, "Stock", new Vector3(CardWidth, step * 0.86f, CardHeight), i % 2 == 0 ? edge : edgeDark);
                if (i >= count - Fan)
                {
                    var back = ArtResolver.CreateSlot(card, ArtSlotKeys.CardBackBattle, catalog, Vector3.up * (step * 0.43f + 0.004f));
                    back.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    back.transform.localScale = new Vector3(CardWidth, CardHeight, 1f);
                }

                cards.Add(card);
            }

            var height = count * step + 0.15f;
            box.size = new Vector3(CardWidth + 0.2f, height, CardHeight + 0.2f);
            box.center = new Vector3(0f, height * 0.5f, 0f);
            Place();
        }

        public void SetHovered(bool value)
        {
            hovered = value;
            rim.SetActive(value);
        }

        private void Update()
        {
            var target = hovered ? 1f : 0f;
            if (Mathf.Approximately(lift, target)) return;
            lift = Mathf.MoveTowards(lift, target, Time.unscaledDeltaTime * 7f);
            Place();
        }

        private void Place()
        {
            var t = Ease.OutCubic(lift);
            for (var i = 0; i < cards.Count; i++)
            {
                // 손으로 쌓은 듯 조금씩 어긋난다(장수 순번으로 정해 매번 같다).
                var skew = ((i * 37) % 11 - 5) * 0.55f;
                var shift = new Vector3(((i * 53) % 7 - 3) * 0.006f, 0f, ((i * 29) % 7 - 3) * 0.006f);
                var fan = i - (cards.Count - Fan);
                var spread = fan >= 0 ? (fan - 1) * 11f * t : 0f;
                var up = fan >= 0 ? (0.08f + fan * 0.07f) * t : 0f;
                cards[i].localPosition = shift + Vector3.up * (0.05f + (i + 0.5f) * step + up);
                cards[i].localRotation = Quaternion.Euler(0f, skew * (1f - t) + spread, 0f);
            }
        }
    }
}
