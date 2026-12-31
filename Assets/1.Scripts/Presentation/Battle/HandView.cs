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
    /// 손패 줄: 카드를 부채꼴로 놓고 마우스 호버(위로 올라옴 + Candle 윤곽)와 클릭(선택)·끌기(N45)를 처리한다.
    /// 손패 루트는 카메라를 향해 기울어 있어 카드가 화면과 평행하게 보인다(ART_BIBLE §3: 손에 든 카드).
    /// 누르고 떼기만 하면 CardClicked(손패 번호, 떼는 순간)로 알리고 선택만 바꾼다. 8px 이상 움직이면 끌기가 시작되고
    /// DragStarted → (놓기) DragEnded로 알린다. 카드를 내는 규칙 호출은 하지 않는다(BattleScreen.Drag.cs가 App 명령에 연결).
    /// </summary>
    public sealed class HandView : MonoBehaviour
    {
        private const float HoverLift = 0.45f;
        private const float HoverScale = 1.12f;
        private const float HoverTowardCamera = 0.3f;
        private const float SelectedLift = 0.12f; // 호버 상승과 겹쳐도 주사위 번호를 덮지 않게(DIFF_REVIEW)
        private const float DragThresholdPixels = 8f; // ART_BIBLE §6.14.4 시작
        private const float DragHeight = 0.6f; // 끄는 동안 카드는 테이블 위 이 높이의 평면에서 포인터를 따라간다
        private const float MaxDragTilt = 10f; // 끄는 방향으로 최대 기울기(도)
        private const float DragTiltPerSpeed = 3f; // 가로 속도(월드 단위/초)당 기울기(도, 시작 값)
        private const float HeldScale = 0.85f; // 제출 자리에서 PlayCardSequence가 쓰는 크기와 같다

        private readonly List<CardView> views = new List<CardView>();
        private Camera cam;
        private ArtSlotCatalog catalog;
        private ICardTextSource textSource;
        private int hoveredIndex = -1;
        private int selectedIndex = -1;

        private int pressIndex = -1;
        private bool pressRefused;
        private Vector2 pressPosition;
        private Vector2? downPoint;
        private Vector2? upPoint;
        private static readonly bool TraceInput = Array.IndexOf(Environment.GetCommandLineArgs(), "-traceCardDrag") >= 0;

        // Windows에서 한 프레임 안에 누르고 움직이면 Mouse.current는 누른 시점에도
        // 이미 이동한 좌표를 준다. 원본 버튼 이벤트의 위치를 보존하고 Update에서만 게임을 진행한다.
        private void OnGUI() { if(!SettingsOverlay.Blocked) CapturePointer(Event.current); }

        private void CapturePointer(Event e)
        {
            if (e.button != 0 || (e.rawType != EventType.MouseDown && e.rawType != EventType.MouseUp)) return;
            var point = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y);
            if (e.rawType == EventType.MouseDown)
            {
                if (!upPoint.HasValue) downPoint = point;
            }
            else if (downPoint.HasValue || pressIndex >= 0 || IsDragging)
            {
                upPoint = point;
            }
        }

        private void OnDisable() => ResetPointerState();

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            downPoint = upPoint = null;
            pressIndex = -1;
            if (IsDragging) EndDrag(false);
        }
        private int dragIndex = -1;
        private Vector3 dragWorldPoint;
        private float dragTilt;
        private int holdIndex = -1;
        private Vector3 holdWorldPoint;

        /// <summary>카드를 눌렀다 뗐을 때(손패 번호, 0부터). 끌기였으면 부르지 않는다.</summary>
        public event Action<int> CardClicked;

        /// <summary>끌기가 시작됐을 때(손패 번호).</summary>
        public event Action<int> DragStarted;

        /// <summary>끌기가 끝났을 때(손패 번호, 제출선 위에서 놓았는가). Esc·우클릭이면 false.</summary>
        public event Action<int, bool> DragEnded;

        /// <summary>끌기를 시작해도 되는가(손패 번호). 설정하지 않으면 끌기를 받지 않는다(안전 기본값).</summary>
        public Func<int, bool> CanBeginDrag { get; set; }

        /// <summary>포인터가 가리키는 테이블 면 위 점(월드, y = 0)이 제출선을 넘었는가. 설정하지 않으면 항상 false.</summary>
        public Func<Vector3, bool> IsOverSubmitLine { get; set; }

        public int Count => views.Count;
        public int SelectedIndex => selectedIndex;
        public int HoveredIndex => hoveredIndex;
        public bool IsDragging => dragIndex >= 0;
        public bool IsHolding => holdIndex >= 0;
        public int DragIndex => dragIndex;

        /// <summary>끄는 중 카드가 제출선을 넘었는가(제출선·제출 구역 테두리를 밝히는 값).</summary>
        public bool IsOverLine { get; private set; }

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
            ResetPointerState();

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

        /// <summary>
        /// 놓은 카드를 월드 점에 붙들어 둔다(사망 경고 확인 중: 결제하지 않은 채 제출 자리 위에 뜬다).
        /// 입력은 받지 않는다. ReleaseHold로 손패에 돌려보내거나 Detach로 내 카드로 가져간다.
        /// </summary>
        public void HoldAt(int index, Vector3 worldPoint)
        {
            if (index < 0 || index >= views.Count) return;
            holdIndex = index;
            holdWorldPoint = worldPoint;
        }

        /// <summary>붙들던 카드를 손패 제자리로 돌려보낸다(0.2초 안팎으로 따라간다).</summary>
        public void ReleaseHold()
        {
            holdIndex = -1;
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
            ResetPointerState();
            view.transform.SetParent(newParent, true);
            view.SetHovered(false);
            view.SetSelected(false);
            return view;
        }

        private void ResetPointerState()
        {
            downPoint = upPoint = null;
            pressIndex = -1;
            pressRefused = false;
            dragIndex = -1;
            holdIndex = -1;
            dragTilt = 0f;
            IsOverLine = false;
        }

        private HandSlotPose[] Poses() => HandFanLayout.Compute(views.Count, BattleLayout.HandZone.Size.x,
            CardView.Width, 1.75f);

        private void Update()
        {
            if(SettingsOverlay.Blocked){OnApplicationFocus(false);return;}
            UpdateHover();
            Layout();
        }

        private void UpdateHover()
        {
            var mouse = Mouse.current;
            var down = downPoint;
            var up = upPoint;
            downPoint = upPoint = null;
            if (mouse == null || cam == null)
            {
                hoveredIndex = -1;
                return;
            }

            if (holdIndex >= 0)
            {
                hoveredIndex = -1;
                return;
            }

            // IMGUI가 버튼 이벤트를 전달하지 않는 프레임에도 새 입력 시스템으로 시작과 끝을 잡는다.
            // 이미 잡은 카드에는 뒤늦게 들어온 누름을 다시 적용하지 않는다.
            var point = up ?? mouse.position.ReadValue();
            if (pressIndex >= 0 || IsDragging) down = null;
            else if (!down.HasValue && mouse.leftButton.wasPressedThisFrame) down = point;
            if (!up.HasValue && mouse.leftButton.wasReleasedThisFrame) up = point;
            var released = up.HasValue;
            if (dragIndex >= 0)
            {
                hoveredIndex = -1;
                UpdateDrag(mouse, point, released);
                return;
            }

            var next = -1;
            var ray = cam.ScreenPointToRay(down ?? point);
            if (Physics.Raycast(ray, out var hit, 200f))
            {
                var card = hit.collider.GetComponentInParent<CardView>();
                if (card != null) next = views.IndexOf(card);
            }
            // 호버로 카드가 들려도 원래 자리의 아래쪽은 계속 잡을 수 있게 한다.
            if (next < 0 && hoveredIndex >= 0 && hoveredIndex < views.Count)
            {
                var plane = new Plane(transform.forward, transform.position);
                if (plane.Raycast(ray, out var distance))
                {
                    var pose = Poses()[hoveredIndex];
                    var local = transform.InverseTransformPoint(ray.GetPoint(distance));
                    var offset = Quaternion.Euler(0f, 0f, -pose.RollDegrees) * (local - new Vector3(pose.X, pose.Y, 0f));
                    if (Mathf.Abs(offset.x) <= CardView.Width * 0.5f && Mathf.Abs(offset.y) <= CardView.Height * 0.5f)
                        next = hoveredIndex;
                }
            }

            if (next >= 0 && down.HasValue)
            {
                pressIndex = next;
                pressRefused = false;
                pressPosition = down.Value;
            }
            if (TraceInput && (down.HasValue || up.HasValue))
                Debug.Log($"CardDrag down={down} up={up} point={point} hit={next} press={pressIndex}");

            if (pressIndex >= 0)
            {
                TryBeginDrag(point);
                if (IsDragging)
                {
                    hoveredIndex = -1;
                    UpdateDrag(mouse, point, released);
                    return;
                }
                if (released)
                {
                    // 누르고 뗐다: 끌지 않았으니 선택만 바꾼다(내지 않는다, N45).
                    if (next == pressIndex)
                    {
                        selectedIndex = selectedIndex == next ? -1 : next;
                        CardClicked?.Invoke(next);
                    }

                    pressIndex = -1;
                }
            }

            hoveredIndex = dragIndex >= 0 ? -1 : next;
        }

        private void TryBeginDrag(Vector2 point)
        {
            if (pressRefused || pressIndex >= views.Count) return;
            if (Vector2.Distance(point, pressPosition) < DragThresholdPixels) return;
            if (CanBeginDrag == null || !CanBeginDrag(pressIndex))
            {
                if (TraceInput) Debug.Log($"CardDrag refused index={pressIndex}");
                pressRefused = true; // 한 번만 묻는다(거절 안내가 프레임마다 뜨지 않게). 떼면 선택만 바뀐다.
                return;
            }

            dragIndex = pressIndex;
            pressIndex = -1;
            selectedIndex = -1;
            dragTilt = 0f;
            IsOverLine = false;
            if (TryPointerPoints(point, out var cardPoint, out _)) dragWorldPoint = cardPoint;
            DragStarted?.Invoke(dragIndex);
        }

        private void UpdateDrag(Mouse mouse, Vector2 point, bool released)
        {
            var keyboard = Keyboard.current;
            var cancel = mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
            if (cancel)
            {
                EndDrag(false);
                return;
            }

            if (TryPointerPoints(point, out var cardPoint, out var tablePoint))
            {
                var speedX = Time.unscaledDeltaTime > 0f ? (cardPoint.x - dragWorldPoint.x) / Time.unscaledDeltaTime : 0f;
                // 끄는 방향으로 기울인다(위쪽이 가는 쪽으로). 화면 기준 오른쪽으로 가면 시계 방향 = 음의 Z 회전.
                var target = Mathf.Clamp(-speedX * DragTiltPerSpeed, -MaxDragTilt, MaxDragTilt);
                dragTilt = Mathf.Lerp(dragTilt, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                dragWorldPoint = cardPoint;
                IsOverLine = IsOverSubmitLine != null && IsOverSubmitLine(tablePoint);
            }

            if (released) EndDrag(IsOverLine && cam.pixelRect.Contains(point));
        }

        // 손패 위를 지나는 동안에는 이웃 카드에 파묻히지 않게 보는 방향으로 당긴다. 화면 위치는 그대로고, 손패에서 멀어지면 원래 높이로 돌아간다.
        private Vector3 InFrontOfHand(Vector3 local)
        {
            var eye = transform.InverseTransformPoint(cam.transform.position) - local;
            if (local.z <= -HoverTowardCamera || eye.z >= 0f) return local;
            var near = Mathf.Clamp01(2f - Mathf.Abs(local.y));
            return local + eye * ((-HoverTowardCamera - local.z) / eye.z * near);
        }

        private void EndDrag(bool dropped)
        {
            var index = dragIndex;
            dragIndex = -1;
            dragTilt = 0f;
            var over = IsOverLine && dropped;
            if (TraceInput) Debug.Log($"CardDrag end index={index} submit={over}");
            IsOverLine = false;
            DragEnded?.Invoke(index, over);
        }

        /// <summary>
        /// 포인터 광선과 두 평면의 교점: cardPoint = 카드가 따라갈 y = 0.6 평면, tablePoint = 테이블 면(y = 0).
        /// 제출선은 테이블 면에 그려져 있어 선을 넘었는지는 화면에서 보이는 대로 tablePoint로 판정한다.
        /// </summary>
        private bool TryPointerPoints(Vector2 point, out Vector3 cardPoint, out Vector3 tablePoint)
        {
            cardPoint = default;
            tablePoint = default;
            var ray = cam.ScreenPointToRay(point);
            var cardPlane = new Plane(Vector3.up, new Vector3(0f, DragHeight, 0f));
            var tablePlane = new Plane(Vector3.up, Vector3.zero);
            if (!cardPlane.Raycast(ray, out var cardDistance) || !tablePlane.Raycast(ray, out var tableDistance)) return false;
            cardPoint = ray.GetPoint(cardDistance);
            tablePoint = ray.GetPoint(tableDistance);
            return true;
        }

        private void Layout()
        {
            var poses = Poses();
            for (var i = 0; i < views.Count; i++)
            {
                var pose = poses[i];
                if (i == dragIndex)
                {
                    // 끄는 카드: 포인터 아래 0.6 높이 평면. 제출선을 넘으면 기울기 0.
                    views[i].SetTarget(InFrontOfHand(transform.InverseTransformPoint(dragWorldPoint)), IsOverLine ? 0f : dragTilt, 1f);
                    views[i].SetHovered(true);
                    views[i].SetSelected(false);
                    continue;
                }

                if (i == holdIndex)
                {
                    views[i].SetTarget(transform.InverseTransformPoint(holdWorldPoint), 0f, HeldScale);
                    views[i].SetHovered(true);
                    views[i].SetSelected(false);
                    continue;
                }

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
