using System.Collections;
using System.Collections.Generic;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 테이블 위 카드 파쇄기(카드 리롤·카드 제거, ART_BIBLE §6.6). 투입구에 카드가 비스듬히 꽂혀 있으면 쓸 수 있다는 뜻이고,
    /// 올리면 카드가 솟고, 쓰면 카드들이 투입구로 빨려 들어가며 몸통이 떨리고 종이 띠가 튄다.
    /// 규칙은 모른다: 장전 여부와 연출 시점은 ShopScreen이 정한다.
    /// </summary>
    internal sealed class ShredderView : MonoBehaviour
    {
        private const float CardTilt = 32f;
        private const float CardWidth = 0.95f;
        private const float CardHeight = CardWidth * 7f / 5f;
        private const float RestDepth = 0.62f;   // 평소 투입구에 잠긴 길이
        private const float HoverRise = 0.24f;
        private const float FeedTime = 0.3f;
        private const float FlyTime = 0.24f;
        private const float Stagger = 0.11f;

        private readonly List<Transform> rollers = new List<Transform>();
        private readonly List<Transform> loaded = new List<Transform>();
        private Transform body;
        private Transform crank;
        private GameObject rim;
        private ArtSlotCatalog catalog;
        private bool hovered;
        private float rise;
        private float spin;

        public ShopHotspot Hotspot { get; private set; }
        public bool Shredding { get; private set; }

        /// <summary>반응(떨림)을 줄 몸통. 위치는 이 뷰 기준 로컬이다.</summary>
        public Transform Body => body;

        public static ShredderView Create(Transform parent, string name, string slotKey, ArtSlotCatalog catalog, Vector3 position)
        {
            var go = PrimitiveFactory.Empty(parent, name, position);
            var view = go.AddComponent<ShredderView>();
            view.catalog = catalog;
            view.body = PrimitiveFactory.Empty(go.transform, "Body").transform;
            var slot = ArtResolver.CreateSlot(view.body, slotKey, catalog);
            foreach (var part in slot.GetComponentsInChildren<Transform>())
            {
                if (part.name == ShredderModel.RollerName) view.rollers.Add(part);
                else if (part.name == ShredderModel.CrankName) view.crank = part;
            }

            view.rim = PrimitiveFactory.Cube(go.transform, "HoverRim", new Vector3(ShredderModel.Width + 0.26f, 0.03f, 1.2f),
                MaterialLibrary.Unlit(ArtPalette.Candle), new Vector3(0f, 0.015f, 0f));
            view.rim.SetActive(false);

            var hit = PrimitiveFactory.Empty(go.transform, name + "Hit", new Vector3(0.06f, 0.6f, 0.15f));
            hit.AddComponent<BoxCollider>().size = new Vector3(ShredderModel.Width + 0.3f, 1.2f, 1.3f);
            view.Hotspot = hit.AddComponent<ShopHotspot>();
            return view;
        }

        /// <summary>투입구에 꽂아 둘 카드(뒷면) 장수. 0이면 빈 파쇄기(지금 쓸 수 없음).</summary>
        public void SetLoaded(int count)
        {
            if (loaded.Count == count) return;
            foreach (var card in loaded) Destroy(card.gameObject);
            loaded.Clear();
            for (var i = 0; i < count; i++)
            {
                var pivot = PrimitiveFactory.Empty(transform, "LoadedCard").transform;
                var spread = i - (count - 1) * 0.5f;
                pivot.localRotation = Quaternion.Euler(CardTilt, 0f, 0f) * Quaternion.Euler(0f, 0f, count == 1 ? -9f : -spread * 9f);
                var back = ArtResolver.CreateSlot(pivot, ArtSlotKeys.CardBackBattle, catalog,
                    new Vector3(spread * 0.1f, CardHeight * 0.5f, -i * 0.012f));
                back.transform.localScale = new Vector3(CardWidth, CardHeight, 1f);
                loaded.Add(pivot);
            }

            PlaceLoaded();
        }

        public void SetHovered(bool value)
        {
            hovered = value;
            rim.SetActive(value);
        }

        private void Update()
        {
            var target = hovered && !Shredding ? 1f : 0f;
            if (!Mathf.Approximately(rise, target))
            {
                rise = Mathf.MoveTowards(rise, target, Time.unscaledDeltaTime * 7f);
                PlaceLoaded();
            }

            var speed = Shredding ? 900f : hovered && loaded.Count > 0 ? 70f : 0f;
            if (speed <= 0f) return;
            spin += speed * Time.unscaledDeltaTime;
            for (var i = 0; i < rollers.Count; i++) rollers[i].localRotation = Quaternion.Euler(i == 0 ? spin : -spin, 0f, 0f);
            if (crank != null) crank.localRotation = Quaternion.Euler(35f + spin * 0.6f, 0f, 0f);
        }

        private void PlaceLoaded()
        {
            var up = Quaternion.Euler(CardTilt, 0f, 0f) * Vector3.up;
            foreach (var card in loaded)
                card.localPosition = ShredderModel.Feed + up * (Ease.OutCubic(rise) * HoverRise - RestDepth);
        }

        /// <summary>
        /// cards(아래 모서리 중앙이 원점이고 로컬 +Z가 카드 위쪽인 진열 상품 루트)를 차례로 갈아 넣는다. 끝나면 각 카드는 꺼진다.
        /// sourceWidth는 배율 1일 때 카드 폭이다.
        /// </summary>
        public IEnumerator Shred(IReadOnlyList<Transform> cards, float sourceWidth)
        {
            Shredding = true;
            foreach (var card in loaded) card.gameObject.SetActive(false);
            var origin = body.localPosition;
            var duration = FlyTime + FeedTime + Stagger * Mathf.Max(0, cards.Count - 1);
            var starts = new Vector3[cards.Count];
            var sizes = new Vector3[cards.Count];
            var turns = new Quaternion[cards.Count];
            for (var i = 0; i < cards.Count; i++)
            {
                starts[i] = cards[i].position;
                sizes[i] = cards[i].localScale;
                turns[i] = cards[i].rotation;
            }

            var up = Quaternion.Euler(CardTilt, 0f, 0f) * Vector3.up;
            var feed = transform.TransformPoint(ShredderModel.Feed);
            var scale = CardWidth / sourceWidth;
            var facing = Quaternion.Euler(CardTilt - 90f, 0f, 0f);
            var nextStrip = FlyTime;
            yield return Tween.Run(duration, Ease.Linear, t =>
            {
                var time = t * duration;
                for (var i = 0; i < cards.Count; i++)
                {
                    var card = cards[i];
                    if (card == null) continue;
                    var local = time - i * Stagger;
                    var fly = Ease.InOutCubic(Mathf.Clamp01(local / FlyTime));
                    var eaten = Mathf.Clamp01((local - FlyTime) / FeedTime);
                    var above = feed + up * 0.12f;
                    var arc = Vector3.up * (Mathf.Sin(fly * Mathf.PI) * 0.7f);
                    card.position = Vector3.Lerp(starts[i], above, fly) + arc - up * (eaten * (CardHeight + 0.2f));
                    card.rotation = Quaternion.Slerp(turns[i], facing, fly);
                    card.localScale = Vector3.Lerp(sizes[i], Vector3.one * scale, fly);
                    if (eaten >= 1f) card.gameObject.SetActive(false);
                }

                if (time < FlyTime) return;
                body.localPosition = origin + new Vector3(Mathf.Sin(time * 95f), Mathf.Abs(Mathf.Sin(time * 71f)) * 0.6f, 0f) * 0.022f;
                body.localScale = new Vector3(1.02f, 0.97f, 1.02f);
                if (time < nextStrip) return;
                nextStrip = time + 0.045f;
                StartCoroutine(ThrowStrip());
            });
            body.localPosition = origin;
            body.localScale = Vector3.one;
            foreach (var card in loaded) card.gameObject.SetActive(true);
            Shredding = false;
        }

        private IEnumerator ThrowStrip()
        {
            var strip = PrimitiveFactory.Cube(transform, "FlyingStrip", new Vector3(0.05f, 0.008f, Random.Range(0.16f, 0.32f)),
                MaterialLibrary.Unlit(ArtPalette.Bone)).transform;
            var from = new Vector3(Random.Range(-0.5f, 0.5f), 0.34f, -0.45f);
            var to = new Vector3(from.x + Random.Range(-0.35f, 0.35f), 0.02f, Random.Range(-0.95f, -0.6f));
            var turn = Random.Range(-140f, 140f);
            yield return Tween.Run(0.34f, Ease.Linear, t =>
            {
                strip.localPosition = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.35f);
                strip.localRotation = Quaternion.Euler((1f - t) * 60f, turn * t, 0f);
            });
            yield return new WaitForSecondsRealtime(0.25f);
            var size = strip.localScale;
            yield return Tween.Run(0.2f, Ease.Linear, t => strip.localScale = size * (1f - t));
            Destroy(strip.gameObject);
        }
    }
}
