using System.Collections;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 예고 카드 칸(N45 T123, ART_BIBLE §6.14.3): 테이블 건너편 적 판넬 앞, 상대 주사위 줄 뒤에 칸 3개(X −1.3 · 0 · +1.3)를 가로로 놓고
    /// 칸마다 얇은 Mustard 테두리 홈을 판다. 칸 위에는 **실제 카드**(전투 카드 앞면 그대로, 손패의 0.7배)를 앞면을 위로 플레이어 쪽 30° 세워 둔다.
    /// 장수·순서·종류는 코어 예고(BattleState.EnemyForecast)의 **목록 위치** 그대로이고, 같은 카드가 두 번 나올 수 있어 칸은 위치(0부터)로만 식별한다.
    /// 예고가 3장을 넘으면 칸 간격을 줄여 오른쪽에 칸을 더한다. 칸 왼쪽에 적 덱 더미(뒷면 + 장수)와 그 옆에 적 버린 더미가 있다. 장수는 코어 값(EnemyDeck.DrawCount·DiscardCount).
    /// 이 뷰는 적 덱이 있는 적에게만 만든다(공격 주사위 적은 칸 테두리까지 그리지 않는다).
    ///
    /// 적 행동 연출(§6.4.2·§6.14.3)은 호출하는 쪽(BattleScreen.EnemyAttackSequence)이 결과 스냅샷(EnemyTurn.Plays·NextForecast)으로 부른다:
    /// <see cref="TakeCard"/>(i번째 칸의 카드를 떼어냄) → <see cref="FlyTo"/>(적 제출 자리 / 적 버린 더미) → <see cref="Dispose"/> → <see cref="DealCards"/>(새 예고가 적 덱에서 빈 칸으로).
    /// 연출 중에는 코어의 현재 예고를 읽지 않고, 연출이 끝난 뒤 <see cref="Show"/>가 한 번 맞춘다.
    /// </summary>
    public sealed class ForecastRowView : MonoBehaviour
    {
        private const string FlightName = "ForecastFlight";

        private sealed class Slot
        {
            public Transform Mount;      // 칸 위에 세운 카드의 받침(자세와 크기를 여기서 준다)
            public GameObject Rim;       // Mustard 테두리 홈
            public GameObject Bed;       // 홈 바닥
            public CardView Card;        // 비어 있으면 null
            public CardDefinition Definition;
        }

        private readonly List<Slot> slots = new List<Slot>();
        private ArtSlotCatalog catalog;
        private ICardTextSource textSource;
        private PileView deckPile;
        private PileView discardPile;

        /// <summary>칸 수(테두리 개수, 빈 칸 포함). 기본 3, 예고가 더 길면 그만큼.</summary>
        public int SlotCount => slots.Count;

        /// <summary>그 칸의 카드 모형(빈 칸이면 null). 호버 정보 UI가 읽는다.</summary>
        public CardView CardAt(int slot) => slot >= 0 && slot < slots.Count ? slots[slot].Card : null;

        /// <summary>그 칸 카드가 앉는 자리(월드). 호버 정보 UI가 읽는다.</summary>
        public Vector3 SlotPosition(int slot) => slot >= 0 && slot < slots.Count ? slots[slot].Mount.position : transform.position;

        public Vector3 DeckTop => deckPile.TopPoint;
        public Vector3 DiscardTop => discardPile.TopPoint;

        public static ForecastRowView Create(Transform parent, ArtSlotCatalog catalog, Camera camera, float pitchDegrees)
        {
            var go = new GameObject("ForecastRow");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ForecastRowView>();
            view.catalog = catalog;
            view.textSource = new DefaultCardTextSource();

            // 예고 칸 왼쪽의 두 숫자가 적 카드 수임을 명시한다.
            view.deckPile = PileView.Create(go.transform, ArtSlotKeys.TableDeckDraw, catalog,
                BattleLayout.OnTable(BattleLayout.EnemyDeckPileSpot), pitchDegrees, camera, caption: "적이 뽑을 카드", plateBehind: true);
            view.deckPile.SetInteractable(false);
            view.discardPile = PileView.Create(go.transform, ArtSlotKeys.TableDeckDiscard, catalog,
                BattleLayout.OnTable(BattleLayout.EnemyDiscardPileSpot), pitchDegrees, camera, caption: "적이 버린 카드", plateBehind: true);
            view.discardPile.SetInteractable(false);

            view.EnsureFrames(BattleLayout.ForecastBaseSlotCount);
            return view;
        }

        // ---------- 칸 배치 ----------

        // i번째 칸의 X: 기본은 −1.3, 0, +1.3. 4칸 이상이면 오른쪽으로 더하고 5칸부터 같은 폭(3.9) 안에 간격을 줄인다.
        private static float SlotX(int index, int count)
        {
            var spacing = count <= BattleLayout.ForecastBaseSlotCount + 1
                ? BattleLayout.ForecastSlotSpacing
                : BattleLayout.ForecastSlotSpacing * BattleLayout.ForecastBaseSlotCount / (count - 1);
            return -BattleLayout.ForecastSlotSpacing + index * spacing;
        }

        private static float CardScale => BattleLayout.ForecastCardScale;
        private static float TiltRadians => BattleLayout.ForecastTiltDegrees * Mathf.Deg2Rad;

        private void EnsureFrames(int count)
        {
            count = Mathf.Max(count, BattleLayout.ForecastBaseSlotCount);
            while (slots.Count > count)
            {
                var last = slots[slots.Count - 1];
                if (last.Mount != null) Destroy(last.Mount.gameObject);
                if (last.Rim != null) Destroy(last.Rim);
                if (last.Bed != null) Destroy(last.Bed);
                slots.RemoveAt(slots.Count - 1);
            }

            while (slots.Count < count) slots.Add(CreateFrame());
            for (var i = 0; i < slots.Count; i++) PlaceFrame(slots[i], i, slots.Count);
        }

        private Slot CreateFrame()
        {
            var slot = new Slot();
            // 카드를 눕힌 발자국 = 가로 카드 폭, 세로 카드 높이 × cos(기울기). 테두리는 그보다 살짝 크게.
            var width = CardView.Width * CardScale;
            var depth = CardView.Height * CardScale * Mathf.Cos(TiltRadians);
            // 카드가 0.9배로 커져 칸 간격(1.3) 안에 테두리가 들어오도록 여백을 줄였다(카드 폭 1.15 + 0.08 = 1.23 < 1.3).
            slot.Rim = PrimitiveFactory.Quad(transform, "ForecastRim", new Vector2(width + 0.08f, depth + 0.08f),
                MaterialLibrary.Unlit(ArtPalette.Mustard), Vector3.zero, facingUp: true);
            slot.Bed = PrimitiveFactory.Quad(transform, "ForecastBed", new Vector2(width + 0.03f, depth + 0.03f),
                MaterialLibrary.Unlit(ArtPalette.FeltDeep), Vector3.zero, facingUp: true);
            slot.Mount = PrimitiveFactory.Empty(transform, "ForecastMount").transform;
            // 카드 앞면(-Z)이 위를 보도록 눕힌 뒤(X 90°) 플레이어 쪽으로 세운 각만큼 위쪽을 뒤로 젖힌다(X 90° − 기울기).
            slot.Mount.rotation = Quaternion.Euler(90f - BattleLayout.ForecastTiltDegrees, 0f, 0f);
            slot.Mount.localScale = Vector3.one * CardScale;
            return slot;
        }

        private static void PlaceFrame(Slot slot, int index, int count)
        {
            var x = SlotX(index, count);
            var z = BattleLayout.ForecastRowZ;
            slot.Rim.transform.position = new Vector3(x, 0.012f, z);
            slot.Bed.transform.position = new Vector3(x, 0.014f, z);
            // 카드 아래 끝이 홈 바닥에 닿도록 중심을 올린다.
            var halfHeight = CardView.Height * CardScale * 0.5f;
            slot.Mount.position = new Vector3(x, 0.04f + halfHeight * Mathf.Sin(TiltRadians), z);
        }

        // ---------- 동기화(연출 사이의 기준 상태) ----------

        /// <summary>
        /// 코어 값으로 칸 카드와 더미 장수를 한 번에 맞춘다(연출이 끝난 뒤·전투 시작·복원). 이미 같은 카드가 같은 칸에 있으면 건드리지 않아 깜빡이지 않는다.
        /// forecast = BattleState.EnemyForecast, drawCount·discardCount = BattleState.EnemyDeck.DrawCount·DiscardCount.
        /// </summary>
        public void Show(IReadOnlyList<CardDefinition> forecast, int drawCount, int discardCount)
        {
            deckPile.SetCount(drawCount);
            discardPile.SetCount(discardCount);
            EnsureFrames(forecast.Count);
            for (var i = 0; i < slots.Count; i++)
            {
                var wanted = i < forecast.Count ? forecast[i] : null;
                if (ReferenceEquals(slots[i].Definition, wanted) && (wanted == null) == (slots[i].Card == null)) continue;
                ClearCard(slots[i]);
                if (wanted != null) SeatCard(slots[i], CreateCard(wanted), wanted);
            }
        }

        private CardView CreateCard(CardDefinition definition)
        {
            // 적 카드는 손패에 없으므로 BattleCard(인스턴스)가 없다. 문구는 손패와 같은 카드 문구 공급자다.
            return CardView.Create(transform, definition, null, catalog, textSource);
        }

        private static void SeatCard(Slot slot, CardView card, CardDefinition definition)
        {
            card.transform.SetParent(slot.Mount, false);
            card.ApplyImmediate(Vector3.zero, 0f, 1f);
            slot.Card = card;
            slot.Definition = definition;
        }

        private static void ClearCard(Slot slot)
        {
            if (slot.Card != null) Object.Destroy(slot.Card.gameObject);
            slot.Card = null;
            slot.Definition = null;
        }

        // ---------- 적 행동 연출 ----------

        /// <summary>
        /// i번째 칸의 카드를 떼어 날릴 수 있게 한다. expected(= 결과 스냅샷의 Plays[i].Card)와 칸의 카드가 다르거나 칸이 비어 있으면 null을 돌려준다
        /// (이때는 화면이 있지도 않은 카드를 지어내지 않고 날리기를 건너뛴다).
        /// </summary>
        public CardView TakeCard(int slotIndex, CardDefinition expected)
        {
            if (slotIndex < 0 || slotIndex >= slots.Count) return null;
            var slot = slots[slotIndex];
            if (slot.Card == null || (expected != null && !ReferenceEquals(slot.Definition, expected))) return null;

            var card = slot.Card;
            slot.Card = null;
            slot.Definition = null;
            var carrier = NewCarrier(card.transform.position, card.transform.rotation, card.transform.lossyScale.x);
            card.transform.SetParent(carrier, true);
            card.ApplyImmediate(Vector3.zero, 0f, 1f);
            return card;
        }

        /// <summary>떼어 낸 카드를 (위치·회전·크기)로 날린다. lift = 날아가는 동안 솟는 높이. 여러 번 이어서 불러도 된다(제출 자리 → 버린 더미).</summary>
        public IEnumerator FlyTo(CardView card, Vector3 toPosition, Quaternion toRotation, float toScale, float seconds, float lift)
        {
            if (card == null || card.transform.parent == null) yield break;
            var carrier = card.transform.parent;
            var fromPosition = carrier.position;
            var fromRotation = carrier.rotation;
            var fromScale = carrier.localScale.x;
            yield return Tween.Run(seconds, Ease.OutCubic, t =>
            {
                if (carrier == null) return;
                carrier.position = Vector3.LerpUnclamped(fromPosition, toPosition, t) + Vector3.up * (lift * Mathf.Sin(t * Mathf.PI));
                carrier.rotation = Quaternion.Slerp(fromRotation, toRotation, t);
                carrier.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
            });
        }

        /// <summary>날리기가 끝난 카드와 운반 오브젝트를 지운다(적 버린 더미에 닿은 뒤).</summary>
        public void Dispose(CardView card)
        {
            if (card == null) return;
            var carrier = card.transform.parent;
            Destroy(card.gameObject);
            if (carrier != null && carrier.name == FlightName) Destroy(carrier.gameObject);
        }

        /// <summary>
        /// 새 예고(결과 스냅샷 EnemyTurn.NextForecast)를 적 덱 더미에서 빈 칸으로 한 장씩 보인다: 뒷면이 위인 채 더미에서 떠올라 칸으로 가며
        /// 뒤집혀(뒷면 → 앞면) 칸 위에 세워진다. 장 사이 대기는 호출하는 쪽의 Pace를 곱한 secondsPerCard 안에 포함돼 있다.
        /// 연출 중 더미 장수는 바꾸지 않는다(끝 동기화 Show가 코어 값으로 맞춘다).
        /// </summary>
        public IEnumerator DealCards(IReadOnlyList<CardDefinition> cards, float secondsPerCard)
        {
            EnsureFrames(cards.Count);
            for (var i = 0; i < cards.Count; i++)
            {
                var slot = slots[i];
                ClearCard(slot);
                var card = CreateCard(cards[i]);
                var flat = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 180f, 0f); // 눕힌 채 뒷면이 위
                var carrier = NewCarrier(DeckTop, flat, 1f);
                card.transform.SetParent(carrier, false);
                card.ApplyImmediate(Vector3.zero, 0f, 1f);

                var fromPosition = carrier.position;
                var toPosition = slot.Mount.position;
                var tilt = BattleLayout.ForecastTiltDegrees;
                yield return Tween.Run(secondsPerCard, Ease.OutCubic, t =>
                {
                    if (carrier == null) return;
                    carrier.position = Vector3.LerpUnclamped(fromPosition, toPosition, t) + Vector3.up * (0.5f * Mathf.Sin(t * Mathf.PI));
                    // 눕힌 90°에서 칸의 세운 각(90° − 기울기)까지, 뒷면(Y 180°)에서 앞면(0°)으로 뒤집는다.
                    carrier.rotation = Quaternion.Euler(Mathf.Lerp(90f, 90f - tilt, t), 0f, 0f) * Quaternion.Euler(0f, Mathf.Lerp(180f, 0f, t), 0f);
                    carrier.localScale = Vector3.one * Mathf.Lerp(1f, CardScale, t);
                });

                var carrierToDestroy = carrier;
                SeatCard(slot, card, cards[i]);
                if (carrierToDestroy != null) Destroy(carrierToDestroy.gameObject);
            }
        }

        private Transform NewCarrier(Vector3 position, Quaternion rotation, float scale)
        {
            var carrier = new GameObject(FlightName).transform;
            carrier.SetParent(transform, false);
            carrier.SetPositionAndRotation(position, rotation);
            carrier.localScale = Vector3.one * scale;
            return carrier;
        }
    }
}
