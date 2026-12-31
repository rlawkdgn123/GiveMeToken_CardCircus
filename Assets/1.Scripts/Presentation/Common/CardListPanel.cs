using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Shop;
using Game.Presentation.Art;
using Game.Presentation.Battle;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 카드 목록 한 칸(T77). 같은 카드를 묶은 칸이면 Count가 장수(기본 1)다. Card는 실제 전투 카드가 있을 때만(없으면 정의만 보인다).
    /// </summary>
    public readonly struct CardListEntry
    {
        public CardDefinition Definition { get; }
        public BattleCard Card { get; }
        public int Count { get; }

        public CardListEntry(CardDefinition definition, BattleCard card = null, int count = 1)
        {
            Definition = definition;
            Card = card;
            Count = count;
        }
    }

    /// <summary>
    /// 카드 목록 3D 간판(N34, T77): 두께·테두리 있는 간판 위에 제목 줄(+보조 줄), 카드 격자(한 줄 6장 × 2줄),
    /// 넘치면 마우스 휠과 세로 스크롤바, 닫기 간판. 묶인 칸(Count &gt; 1)은 오른쪽 아래에 ×N 명판. 뒤 어둠 덮개만 평면 예외다.
    /// 바깥(덮개) 클릭·닫기 간판·우클릭으로 닫힌다. 카드는 Battle.CardView를 그대로 쓰고 칸 순서는 넘긴 그대로다.
    /// onPick이 있으면 선택 모드(호버 Candle 테두리, 누르면 칸 번호 전달, 닫기는 호출 쪽), 없으면 보기 전용.
    /// 열려 있는 동안 다른 사물의 레이캐스트는 덮개·간판 충돌체에 막힌다. 설정 패널이 열리면 목록 입력을 멈춘다.
    /// </summary>
    public sealed class CardListPanel : MonoBehaviour
    {
        public const int Columns = 6;
        public const int Rows = 2;
        public const int PageSize = Columns * Rows;

        private const float Gap = 0.12f;
        private const float BadgeWidth = 0.62f;
        private const float BadgeHeight = 0.24f;
        private const float BadgeGap = 0.04f;
        private const float GridWidth = 10f;
        private const float TrackX = 4.93f;
        private const float TrackTop = 2.22f;
        private const float TrackBottom = -2.05f;
        private const float BoardWidth = GridWidth + 0.7f;
        private const float BoardHeight = 7.0f;
        private const float TitleY = 2.87f;
        private const float NoteY = 2.55f;
        private const float GridTop = 2.3f;
        private const float NavY = -2.9f;
        private const float CardZ = -0.05f;
        private const float CoverZ = 0.6f;
        private const float ScreenFill = 0.88f;

        private readonly List<CardView> views = new List<CardView>();
        private readonly Dictionary<CardView, int> indexOf = new Dictionary<CardView, int>();
        private Camera cam;
        private Action<int> onPick;
        private Collider cover;
        private Collider closeButton;
        private Collider prevButton;
        private Collider nextButton;
        private TextMeshPro closeLabel;
        private GameObject prevArrow;
        private GameObject nextArrow;
        private TextMeshPro pageText;
        private Transform scrollTrack;
        private Transform scrollThumb;
        private bool draggingThumb;
        private float thumbGrab;
        private int TotalRows => (views.Count + Columns - 1) / Columns;
        private int MaxRow => Mathf.Max(0, TotalRows - Rows);
        private float ThumbHeight => Mathf.Max(0.32f, (TrackTop - TrackBottom) * Rows / Mathf.Max(Rows, TotalRows));
        private CardView hoveredCard;
        private int openedFrame;
        private bool closed;
        private bool mustPick;

        /// <summary>닫힐 때 한 번(닫기 간판·바깥 클릭·Esc·Close 모두).</summary>
        public event Action Closed;

        public bool IsOpen => !closed;
        public bool IsPickMode => onPick != null;
        public int Page { get; private set; }
        public int PageCount { get; private set; }

        /// <summary>
        /// 목록을 연다. worldCenter는 간판 중심(보통 CenterInFront), pitchDegrees는 그 화면의 카메라 pitch(간판이 화면과 평행).
        /// 간판은 그 거리에서 화면에 맞도록 균일 축소된다. title은 호출 쪽이 deck.view.deck/draw/discard로 만든 문구(총 장수 포함),
        /// note는 제목 아래 보조 줄(드로우 더미면 deck.view.drawHint). onPick은 entries 기준 칸 번호를 받는다.
        /// </summary>
        public static CardListPanel Open(Transform parent, Camera camera, ArtSlotCatalog catalog, Vector3 worldCenter,
            float pitchDegrees, string title, IReadOnlyList<CardListEntry> entries, Action<int> onPick = null,
            string note = null, ICardTextSource textSource = null, BigInteger baseCardFaceBonus = default)
        {
            var go = new GameObject("CardListPanel");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldCenter, Quaternion.Euler(pitchDegrees, 0f, 0f));
            var panel = go.AddComponent<CardListPanel>();
            panel.cam = camera;
            panel.onPick = onPick;
            panel.openedFrame = Time.frameCount;
            go.transform.localScale = Vector3.one * FitScale(camera, worldCenter);
            panel.Build(catalog, title, note, entries ?? Array.Empty<CardListEntry>(), textSource ?? new DefaultCardTextSource(),
                baseCardFaceBonus);
            panel.ShowPage(0);
            return panel;
        }

        /// <summary>카메라 앞 distance 지점. 테이블 위 사물(손패·레일)보다 카메라에 가깝게 둬 가려지지 않게 한다.</summary>
        public static Vector3 CenterInFront(Camera camera, float distance = 6f) =>
            camera.transform.position + camera.transform.forward * distance;

        /// <summary>
        /// 묶음·정렬 도우미(T77): Definition.Id로 묶어 Count를 채우고 tierOrder 오름차순 → 카드 ID 자연순(N2 &lt; N10, 언어 무관).
        /// tierOrder 값은 호출 쪽이 데이터(ShopCardTier, IsBasic)에서 그대로 넘긴다(강한 → 일반 → 기본이 되도록 작은 값부터).
        /// </summary>
        public static List<CardListEntry> GroupAndSort(IEnumerable<CardDefinition> cards, Func<CardDefinition, int> tierOrder)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var definitions = new List<CardDefinition>();
            foreach (var card in cards ?? Enumerable.Empty<CardDefinition>())
            {
                if (card == null) continue;
                if (counts.TryGetValue(card.Id, out var count))
                {
                    counts[card.Id] = count + 1;
                    continue;
                }
                counts[card.Id] = 1;
                definitions.Add(card);
            }

            return definitions
                .OrderBy(card => tierOrder != null ? tierOrder(card) : 0)
                .ThenBy(card => card.Id, Comparer<string>.Create(CompareNaturalId))
                .Select(card => new CardListEntry(card, null, counts[card.Id]))
                .ToList();
        }

        /// <summary>카드 ID 자연순: 앞 글자는 서수 비교, 이어지는 숫자는 값으로 비교(N2 &lt; N10). 언어 설정과 무관.</summary>
        private static int CompareNaturalId(string a, string b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    var si = i;
                    var sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    var na = a.Substring(si, i - si).TrimStart('0');
                    var nb = b.Substring(sj, j - sj).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length.CompareTo(nb.Length);
                    var digits = string.CompareOrdinal(na, nb);
                    if (digits != 0) return digits;
                    continue;
                }
                if (a[i] != b[j]) return a[i].CompareTo(b[j]);
                i++;
                j++;
            }
            var rest = (a.Length - i).CompareTo(b.Length - j);
            return rest != 0 ? rest : string.CompareOrdinal(a, b);
        }

        /// <summary>항목(실제 전투 카드 포함)을 받는 묶음·정렬. 묶음의 Card는 그 ID의 첫 장이다(상점처럼 정의만 넘기면 null).</summary>
        public static List<CardListEntry> GroupAndSort(IEnumerable<CardListEntry> entries, Func<CardDefinition, int> tierOrder)
        {
            var list = (entries ?? Enumerable.Empty<CardListEntry>()).Where(entry => entry.Definition != null).ToList();
            var firstCard = new Dictionary<string, BattleCard>(StringComparer.Ordinal);
            foreach (var entry in list)
                if (entry.Card != null && !firstCard.ContainsKey(entry.Definition.Id)) firstCard[entry.Definition.Id] = entry.Card;

            return GroupAndSort(list.SelectMany(entry => Enumerable.Repeat(entry.Definition, Math.Max(1, entry.Count))), tierOrder)
                .Select(group => new CardListEntry(group.Definition,
                    firstCard.TryGetValue(group.Definition.Id, out var card) ? card : null, group.Count))
                .ToList();
        }

        /// <summary>
        /// 등급 순위(T77 강한 → 일반 → 기본): 상점 카드 설정의 Tier를 그대로 읽어 Strong 0, Normal 1,
        /// 목록에 없거나 IsBasic인 카드 2. 등급 조회 공개 API가 생기면 그쪽으로 바꾼다.
        /// </summary>
        public static Func<CardDefinition, int> TierRankFrom(IEnumerable<ShopCardProduct> products)
        {
            var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var product in products ?? Enumerable.Empty<ShopCardProduct>())
            {
                if (product?.Card == null) continue;
                var rank = product.IsBasic ? 2 : product.Tier == ShopCardTier.Strong ? 0 : 1;
                if (!ranks.TryGetValue(product.Card.Id, out var existing) || rank < existing) ranks[product.Card.Id] = rank;
            }

            return card => card != null && ranks.TryGetValue(card.Id, out var rank) ? rank : 2;
        }

        /// <summary>꼭 한 장을 골라야 하는 보상 선택: 닫기 간판을 없애고 바깥 클릭·우클릭으로 닫히지 않게 한다.</summary>
        public void RequirePick()
        {
            mustPick = true;
            closeButton.gameObject.SetActive(false);
            closeLabel.gameObject.SetActive(false);
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            Closed?.Invoke();
            Destroy(gameObject);
        }

        public void ShowPage(int page)
        {
            Page = Mathf.Clamp(page, 0, Mathf.Max(0, PageCount - 1));
            SetHoveredCard(null);
            var first = Page * Columns;
            for (var i = 0; i < views.Count; i++)
            {
                var visible = i >= first && i < first + PageSize;
                views[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var position = SlotPosition(i - first, out var scale);
                views[i].ApplyImmediate(position, 0f, scale);
            }

            var paged = PageCount > 1;
            pageText.gameObject.SetActive(paged);
            pageText.text = $"{first + 1}–{Mathf.Min(views.Count, first + PageSize)} / {views.Count}";
            Fit(pageText, 1.74f);
            scrollTrack.gameObject.SetActive(paged);
            if (paged)
            {
                float travel = TrackTop - TrackBottom - ThumbHeight;
                scrollThumb.localPosition = new Vector3(0f, (0.5f - (float)Page / MaxRow) * travel, -0.02f);
                scrollThumb.localScale = new Vector3(0.16f, ThumbHeight, 1f);
            }
            prevButton.gameObject.SetActive(paged && Page > 0);
            nextButton.gameObject.SetActive(paged && Page < PageCount - 1);
        }

        private static float FitScale(Camera camera, Vector3 center)
        {
            if (camera == null) return 1f;
            var distance = Vector3.Dot(center - camera.transform.position, camera.transform.forward);
            if (distance <= camera.nearClipPlane) return 1f;
            var visibleHeight = 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var visibleWidth = visibleHeight * camera.aspect;
            return Mathf.Min(visibleHeight * ScreenFill / BoardHeight, visibleWidth * ScreenFill / BoardWidth);
        }

        private void Build(ArtSlotCatalog catalog, string title, string note, IReadOnlyList<CardListEntry> entries,
            ICardTextSource textSource, BigInteger baseCardFaceBonus)
        {
            // 뒤 어둠 덮개(N34 예외: 평면). 바깥 클릭 판정과 뒤 사물 입력 차단을 겸한다.
            var coverQuad = PrimitiveFactory.Quad(transform, "Cover", new Vector2(80f, 50f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.62f), null, true), new Vector3(0f, 0f, CoverZ));
            cover = coverQuad.AddComponent<BoxCollider>();

            var board = ArtResolver.CreateSlot(transform, ArtSlotKeys.UiPanel, catalog);
            board.transform.localScale = new Vector3(BoardWidth, BoardHeight, 1f);
            var boardBox = board.gameObject.AddComponent<BoxCollider>();
            boardBox.center = new Vector3(0f, 0f, 0.05f);
            boardBox.size = new Vector3(1f, 1f, 0.1f);

            // 화면 앞쪽이라 장면 조명이 닿지 않으므로 간판 몰딩이 읽히게 앞 위에서 비추는 보조등을 둔다(팀장 승인).
            var lamp = new GameObject("PanelLamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(0f, 2f, -5f);
            lamp.type = LightType.Point;
            lamp.color = ArtPalette.Bone;
            lamp.range = 12f * transform.lossyScale.x;
            lamp.intensity = 8f;
            lamp.shadows = LightShadows.None;

            var titleText = PrimitiveFactory.Text(transform, "Title", title ?? string.Empty, 3.6f, ArtPalette.Bone,
                new Vector3(-0.6f, TitleY - 0.08f, -0.02f), true);
            Fit(titleText, BoardWidth - 3.8f);
            if (!string.IsNullOrEmpty(note))
            {
                var noteText = PrimitiveFactory.Text(transform, "Note", note, 2f, ArtPalette.BoneDim,
                    new Vector3(-0.6f, NoteY, -0.02f), false);
                Fit(noteText, BoardWidth - 3.8f);
            }

            var closePosition = new Vector3(BoardWidth * 0.5f - 1.36f, TitleY - 0.14f, -0.02f);
            closeButton = Button(catalog, "Close", new Vector2(1.5f, 0.6f), closePosition);
            // 글자는 슬롯 밖 형제(실제 그림으로 바뀌어도 유지).
            closeLabel = PrimitiveFactory.Text(transform, "CloseLabel", UiText.Get("cardlist.close", "닫기"), 2.4f,
                ArtPalette.Bone, closePosition + new Vector3(0f, 0f, -0.02f), true);
            Fit(closeLabel, 1.5f * 0.8f);

            prevButton = Button(catalog, "PrevPage", new Vector2(0.9f, 0.6f), new Vector3(-1.4f, NavY, -0.02f));
            prevArrow = Arrow(prevButton.transform, 90f);
            nextButton = Button(catalog, "NextPage", new Vector2(0.9f, 0.6f), new Vector3(1.4f, NavY, -0.02f));
            nextArrow = Arrow(nextButton.transform, -90f);
            pageText = PrimitiveFactory.Text(transform, "PageNumber", string.Empty, 2.4f, ArtPalette.Bone,
                new Vector3(0f, NavY, -0.02f), true);

            scrollTrack = PrimitiveFactory.Empty(transform, "ScrollTrack").transform;
            scrollTrack.localPosition = new Vector3(TrackX, (TrackTop + TrackBottom) * 0.5f, CardZ);
            PrimitiveFactory.Quad(scrollTrack, "Rail", new Vector2(0.11f, TrackTop - TrackBottom),
                MaterialLibrary.Unlit(ArtPalette.Soot));
            scrollThumb = PrimitiveFactory.Quad(scrollTrack, "Thumb", Vector2.one,
                MaterialLibrary.Unlit(ArtPalette.Mustard)).transform;

            var cards = PrimitiveFactory.Empty(transform, "Cards").transform;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.Definition == null) continue;
                var view = CardView.Create(cards, entry.Definition, entry.Card, catalog, textSource, baseCardFaceBonus);
                if (entry.Count > 1) AddCountBadge(view.transform, entry.Count);
                views.Add(view);
                indexOf[view] = i;
            }
            PageCount = MaxRow + 1;

            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>묶인 칸의 장수 명판 ×N(deck.view.count): 카드 하단 밖에 오른쪽 정렬. 숫자는 묶인 실제 장수 그대로.</summary>
        private static void AddCountBadge(Transform card, int count)
        {
            var position = new Vector3(CardView.Width * 0.5f - BadgeWidth * 0.5f,
                -CardView.Height * 0.5f - BadgeHeight * 0.5f - BadgeGap, -0.03f);
            PanelModels.Create(card, "CountBadge", new Vector2(BadgeWidth, BadgeHeight), position, ArtPalette.Soot, 0.06f);
            var label = PrimitiveFactory.Text(card, "CountText",
                UiText.Format("deck.view.count", "×{0}", BigNumberFormat.ToText(count)), 1.95f, ArtPalette.Bone,
                position + new Vector3(0f, 0f, -0.02f), true);
            Fit(label, BadgeWidth * 0.85f);
        }

        // 목록 길이와 무관하게 첫 줄 왼쪽부터 고정 크기로 채운다.
        private static Vector3 SlotPosition(int index, out float scale)
        {
            const float bottom = NavY + 0.4f;
            const float cellHeight = CardView.Height + BadgeGap + BadgeHeight;
            const float left = -GridWidth * 0.5f;
            const float width = GridWidth - 0.36f;
            const float pitch = width / Columns;
            scale = Mathf.Min((pitch - Gap) / CardView.Width,
                (GridTop - bottom - (Rows - 1) * Gap) / (Rows * cellHeight));
            var x = left + (index % Columns + 0.5f) * pitch;
            var y = GridTop - CardView.Height * scale * 0.5f - (index / Columns) * (cellHeight * scale + Gap);
            return new Vector3(x, y, CardZ);
        }

        private bool Scroll(Mouse mouse, Ray ray)
        {
            if (MaxRow == 0) return false;
            var wheel = mouse.scroll.ReadValue().y;
            if (!mouse.leftButton.isPressed) draggingThumb = false;
            if (!draggingThumb && wheel != 0f)
            {
                ShowPage(Page + (wheel > 0 ? -1 : 1));
                return true;
            }

            if (!draggingThumb && !mouse.leftButton.wasPressedThisFrame) return false;
            var plane = new Plane(transform.forward, scrollTrack.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 p = transform.InverseTransformPoint(ray.GetPoint(distance));
            if (!draggingThumb)
            {
                if (Mathf.Abs(p.x - TrackX) > 0.23f || p.y < TrackBottom || p.y > TrackTop) return false;
                draggingThumb = true;
                float offset = p.y - scrollTrack.localPosition.y - scrollThumb.localPosition.y;
                thumbGrab = Mathf.Abs(offset) <= ThumbHeight * 0.5f ? offset : 0f;
            }
            float fraction = Mathf.InverseLerp(TrackTop - ThumbHeight / 2f, TrackBottom + ThumbHeight / 2f, p.y - thumbGrab);
            var row = Mathf.RoundToInt(fraction * MaxRow);
            if (row != Page) ShowPage(row);
            return true;
        }

        private Collider Button(ArtSlotCatalog catalog, string name, Vector2 size, Vector3 position)
        {
            var slot = ArtResolver.CreateSlot(transform, ArtSlotKeys.UiButton, catalog, position);
            slot.name = name;
            slot.transform.localScale = new Vector3(size.x, size.y, 1f);
            var box = slot.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, 0.05f);
            box.size = new Vector3(1f, 1f, 0.1f);
            return box;
        }

        private static GameObject Arrow(Transform button, float roll)
        {
            var arrow = ProceduralModels.Triangle(button, ArtPalette.Bone);
            arrow.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            arrow.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            // 버튼 배율과 상관없이 정삼각형에 가깝게 보이도록 크기를 나눠 준다.
            var parentScale = button.localScale;
            arrow.transform.localScale = new Vector3(0.36f / parentScale.x, 0.36f / parentScale.y, 1f);
            return arrow;
        }

        private static void Fit(TextMeshPro label, float maxWidth)
        {
            var width = label.GetPreferredValues(label.text).x;
            if (width > maxWidth) label.fontSize *= maxWidth / width;
        }

        private void SetHoveredCard(CardView view)
        {
            if (hoveredCard == view) return;
            if (hoveredCard != null) hoveredCard.SetHovered(false);
            hoveredCard = view;
            if (hoveredCard != null) hoveredCard.SetHovered(true);
        }

        private void Update()
        {
            if (Game.Presentation.SettingsOverlay.Blocked || closed) return;
            // 목록을 연 클릭이 같은 프레임에 덮개 클릭으로 다시 읽히지 않게 한다.
            if (Time.frameCount == openedFrame) return;

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame && !mustPick)
            {
                Close();
                return;
            }
            if (mouse == null || cam == null) return;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Scroll(mouse, ray)) return;
            Collider hitCollider = null;
            if (Physics.Raycast(ray, out var hit, 200f)) hitCollider = hit.collider;

            var card = hitCollider != null ? hitCollider.GetComponentInParent<CardView>() : null;
            var pickable = card != null && IsPickMode && indexOf.ContainsKey(card);
            SetHoveredCard(card != null && indexOf.ContainsKey(card) ? card : null);

            SetButtonHover(closeButton, closeLabel, null, hitCollider);
            SetButtonHover(prevButton, null, prevArrow, hitCollider);
            SetButtonHover(nextButton, null, nextArrow, hitCollider);

            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (pickable) onPick(indexOf[card]);
            else if (hitCollider == closeButton || hitCollider == cover)
            {
                if (!mustPick) Close();
            }
            else if (hitCollider == prevButton) ShowPage(Page - 1);
            else if (hitCollider == nextButton) ShowPage(Page + 1);
        }

        private static void SetButtonHover(Collider button, TextMeshPro label, GameObject arrow, Collider hit)
        {
            var over = hit != null && hit == button;
            if (label != null)
            {
                label.color = over ? (Color)ArtPalette.Candle : ArtPalette.Bone;
                label.fontStyle = over ? FontStyles.Bold | FontStyles.Underline : FontStyles.Bold;
            }
            if (arrow != null)
                arrow.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Unlit(over ? ArtPalette.Candle : ArtPalette.Bone);
        }
    }
}
