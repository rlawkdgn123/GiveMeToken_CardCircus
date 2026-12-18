using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using UnityEngine;
using UnityEngine.InputSystem;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>손패 한 칸의 내용. Card가 null이면 샘플·미리보기 카드다.</summary>
    public readonly struct HandEntry
    {
        public CardDefinition Definition { get; }
        public BattleCard Card { get; }

        public HandEntry(CardDefinition definition, BattleCard card = null)
        {
            Definition = definition;
            Card = card;
        }
    }

    /// <summary>
    /// 손패 줄: 카드를 부채꼴로 놓고 마우스 호버(위로 올라옴 + Candle 윤곽)와 클릭(선택)을 처리한다.
    /// 손패 루트는 카메라를 향해 기울어 있어 카드가 화면과 평행하게 보인다(ART_BIBLE §3: 손에 든 카드).
    /// 클릭은 CardClicked(손패 번호)로만 알리고 카드를 내는 규칙 호출은 하지 않는다(P5에서 App 명령에 연결).
    /// </summary>
    public sealed class HandView : MonoBehaviour
    {
        private const float HoverLift = 0.45f;
        private const float HoverScale = 1.12f;
        private const float HoverTowardCamera = 0.3f;
        private const float SelectedLift = 0.12f; // 호버 상승과 겹쳐도 주사위 번호를 덮지 않게(DIFF_REVIEW)

        private readonly List<CardView> views = new List<CardView>();
        private Camera cam;
        private ArtSlotCatalog catalog;
        private ICardTextSource textSource;
        private int hoveredIndex = -1;
        private int selectedIndex = -1;

        /// <summary>카드를 눌렀을 때(손패 번호, 0부터).</summary>
        public event Action<int> CardClicked;

        public int Count => views.Count;
        public int SelectedIndex => selectedIndex;
        public int HoveredIndex => hoveredIndex;
        public CardView ViewAt(int index) => views[index];

        public static HandView Create(Transform parent, Camera camera, ArtSlotCatalog catalog, ICardTextSource textSource,
            Vector3 worldPosition, float pitchDegrees)
        {
            var go = new GameObject("Hand");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            var view = go.AddComponent<HandView>();
            view.cam = camera;
            view.catalog = catalog;
            view.textSource = textSource ?? new DefaultCardTextSource();
            return view;
        }

        public void SetCards(IReadOnlyList<HandEntry> entries, BigInteger baseCardFaceBonus = default)
        {
            foreach (var view in views)
            {
                if (view != null) Destroy(view.gameObject);
            }

            views.Clear();
            hoveredIndex = -1;
            selectedIndex = -1;

            foreach (var entry in entries)
            {
                views.Add(CardView.Create(transform, entry.Definition, entry.Card, catalog, textSource, baseCardFaceBonus));
            }

            var poses = Poses();
            for (var i = 0; i < views.Count; i++)
            {
                views[i].ApplyImmediate(new Vector3(poses[i].X, poses[i].Y, 0f), poses[i].RollDegrees, 1f);
            }
        }

        /// <summary>
        /// 뽑은 카드 한 장을 손패 끝에 넣는다(T105-D 손패 교체 연출). worldFrom(드로우 더미 맨 위)에서 시작하고 손패가 한 장 늘어난
        /// 부채꼴의 제 자리로 Layout()이 끌어온다. 다른 카드도 같은 방식으로 새 자리로 벌어진다.
        /// </summary>
        public CardView AddDrawn(HandEntry entry, Vector3 worldFrom, float startScale, BigInteger baseCardFaceBonus = default)
        {
            var view = CardView.Create(transform, entry.Definition, entry.Card, catalog, textSource, baseCardFaceBonus);
            views.Add(view);
            hoveredIndex = -1;
            view.ApplyImmediate(transform.InverseTransformPoint(worldFrom), 0f, startScale);
            return view;
        }

        /// <summary>카드 한 장에 사망 경고를 건다(§6.11). 판정 값은 호출하는 쪽이 코어에서 받아 넘긴다.</summary>
        public void SetFatalWarning(int index, bool fatal)
        {
            if (index >= 0 && index < views.Count) views[index].SetFatalWarning(fatal);
        }

        public void ClearSelection()
        {
            selectedIndex = -1;
        }

        /// <summary>카드 한 장을 손패에서 떼어 다른 부모로 옮긴다(낸 카드 연출용). 월드 위치는 유지되고 손패는 남은 카드로 다시 펼쳐진다.</summary>
        public CardView Detach(int index, Transform newParent)
        {
            if (index < 0 || index >= views.Count) return null;
            var view = views[index];
            views.RemoveAt(index);
            hoveredIndex = -1;
            selectedIndex = -1;
            view.transform.SetParent(newParent, true);
            view.SetHovered(false);
            view.SetSelected(false);
            return view;
        }

        private HandSlotPose[] Poses() => HandFanLayout.Compute(views.Count, BattleLayout.HandZone.Size.x,
            CardView.Width, 1.75f);

        private void Update()
        {
            UpdateHover();
            Layout();
        }

        private void UpdateHover()
        {
            var mouse = Mouse.current;
            var next = -1;
            if (mouse != null && cam != null)
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var hit, 200f))
                {
                    var card = hit.collider.GetComponentInParent<CardView>();
                    if (card != null) next = views.IndexOf(card);
                }

                if (next >= 0 && mouse.leftButton.wasPressedThisFrame)
                {
                    selectedIndex = selectedIndex == next ? -1 : next;
                    CardClicked?.Invoke(next);
                }
            }

            hoveredIndex = next;
        }

        private void Layout()
        {
            var poses = Poses();
            for (var i = 0; i < views.Count; i++)
            {
                var pose = poses[i];
                var hovered = i == hoveredIndex;
                var selected = i == selectedIndex;
                var lift = (hovered ? HoverLift : 0f) + (selected ? SelectedLift : 0f);
                // 부모(손패 루트)가 카메라를 향해 기울어 있어 로컬 -Z가 카메라 쪽이다. 호버 카드는 앞으로 나와 겹침 위에 보인다.
                var depth = hovered ? -HoverTowardCamera : -0.01f * i;
                views[i].SetTarget(new Vector3(pose.X, pose.Y + lift, depth), pose.RollDegrees, hovered ? HoverScale : 1f);
                views[i].SetHovered(hovered);
                views[i].SetSelected(selected);
            }
        }
    }
}
