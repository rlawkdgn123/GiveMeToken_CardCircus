using System.Collections.Generic;
using Game.Core.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 호버 정보 UI(ART_BIBLE §6.14.5, N45, T127) 연결. 대상은 손패 카드·예고 카드·적 판넬·적 정보 간판이고, 한 번에 하나만 연다.
    /// 포인터가 같은 대상 위에 0.25초 머물면 열고, 이탈·연출(sequenceBusy)·더미 목록·끌기와 치명 확인 간판·레버리지 간판·전투 종료면 닫는다.
    /// 화면 파괴·비활성 때는 패널이 스스로 닫는다(HoverInfoPanel.OnDisable). 값은 코어(BattleState·카드 정의)에서 읽을 뿐 계산하지 않는다.
    /// BattleScreen.LateUpdate가 UpdateHoverInfo()를 한 번 부른다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float HoverDwellSeconds = 0.25f;

        private enum HoverKind
        {
            None,
            HandCard,
            ForecastCard,
            Enemy
        }

        private HoverInfoPanel hoverPanel;
        private HoverKind hoverKind;
        private int hoverIndex = -1;
        private float hoverSince;
        private readonly List<Renderer> hoverRenderers = new List<Renderer>();
        private readonly ICardTextSource hoverCardText = new DefaultCardTextSource();

        private readonly List<CardView> hoverForecastCards = new List<CardView>();

        /// <summary>
        /// 예고 카드 칸의 카드 뷰(목록 위치 = 코어 EnemyForecast 위치, 칸 번호 = 목록 번호). ForecastRowView의 공개 멤버 SlotCount·CardAt만 읽는다.
        /// 빈 칸은 null이다. 예고 칸이 없는 적(적 덱 없음)이면 null을 돌려 예고 카드 호버는 없다.
        /// </summary>
        private IReadOnlyList<CardView> ForecastHoverCards()
        {
            if (forecastRow == null) return null;
            hoverForecastCards.Clear();
            for (var slot = 0; slot < forecastRow.SlotCount; slot++) hoverForecastCards.Add(forecastRow.CardAt(slot));
            return hoverForecastCards;
        }

        private bool HoverBlocked() =>
            run == null || run.Battle == null || run.Battle.Status != BattleStatus.Ongoing ||
            sequenceBusy || PileListOpen || IsDragBusy || IsChoosingLeverage;

        private void UpdateHoverInfo()
        {
            var mouse = Mouse.current;
            if (HoverBlocked() || mouse == null || cam == null)
            {
                CloseHoverInfo();
                return;
            }

            var pointer = mouse.position.ReadValue();
            var kind = FindHoverTarget(pointer, out var index, out var anchor);
            if (kind == HoverKind.None)
            {
                CloseHoverInfo();
                return;
            }

            // 대상이 바뀌면 지금 것을 닫고 머문 시간을 다시 센다.
            if (kind != hoverKind || index != hoverIndex)
            {
                CloseHoverInfo();
                hoverKind = kind;
                hoverIndex = index;
                hoverSince = Time.unscaledTime;
                return;
            }

            var side = kind == HoverKind.HandCard ? HoverInfoPanel.Side.Above : HoverInfoPanel.Side.Below;
            if (hoverPanel != null && hoverPanel.IsShown)
            {
                hoverPanel.Place(anchor, side); // 카드가 들리거나 적이 숨 쉬어도 곁에 붙어 있게
                return;
            }

            if (Time.unscaledTime - hoverSince < HoverDwellSeconds) return;
            if (hoverPanel == null) hoverPanel = HoverInfoPanel.Create(transform);
            hoverPanel.Show(BuildHoverText(kind, index), anchor, side);
        }

        private void CloseHoverInfo()
        {
            if (hoverPanel != null) hoverPanel.Hide();
            hoverKind = HoverKind.None;
            hoverIndex = -1;
        }

        private string BuildHoverText(HoverKind kind, int index)
        {
            var battle = run.Battle;
            switch (kind)
            {
                case HoverKind.HandCard:
                {
                    var card = battle.Hand[index].Definition;
                    var copy = battle.Hand[index];
                    var body = hoverCardText.Describe(card, run.BaseCardFaceBonus);
                    if (copy.Preservation > 0 || copy.Retentions > 0)
                        body += $"\n보존 {copy.Preservation} · 누적 유지 {copy.Retentions}회";
                    if (copy.DiscardCount > 0) body += $"\n이번 전투 버림 {copy.DiscardCount}회";
                    body += HoverInfoText.Conditions(battle, true);
                    return HoverInfoText.Card(card, body, run.GetCardGrade(card.Id), battle.PreviewCard(index).Cost);
                }
                case HoverKind.ForecastCard:
                {
                    // 적 카드: 비용·등급 줄 없이 이름·주사위 칸·효과만(적은 체력을 내지 않고 상점 등급도 없다).
                    var card = battle.EnemyForecast[index];
                    return HoverInfoText.Card(card, hoverCardText.Describe(card) + HoverInfoText.Conditions(battle, false), null);
                }
                default:
                    return HoverInfoText.Enemy(battle);
            }
        }

        /// <summary>포인터 아래 대상. 손패 → 예고 카드 → 적 순서이고, 적은 다른 물체(주사위·카드 등)에 가려지지 않았을 때만 잡는다.</summary>
        private HoverKind FindHoverTarget(Vector2 pointer, out int index, out Rect anchor)
        {
            index = -1;
            anchor = default;
            var battle = run.Battle;

            var handIndex = hand.HoveredIndex;
            if (handIndex >= 0 && handIndex < battle.Hand.Count && ScreenRectOf(hand.ViewAt(handIndex).transform, out anchor))
            {
                index = handIndex;
                return HoverKind.HandCard;
            }

            var hasHit = Physics.Raycast(cam.ScreenPointToRay(pointer), out var hit, 200f);
            var forecast = ForecastHoverCards();
            if (hasHit && forecast != null)
            {
                var view = hit.collider.GetComponentInParent<CardView>();
                for (var i = 0; view != null && i < forecast.Count && i < battle.EnemyForecast.Count; i++)
                {
                    if (forecast[i] != view || !ScreenRectOf(view.transform, out anchor)) continue;
                    index = i;
                    return HoverKind.ForecastCard;
                }
            }

            if (!hasHit)
            {
                if (enemyStandee != null && ScreenRectOf(enemyStandee.transform, out anchor) && anchor.Contains(pointer)) return HoverKind.Enemy;
                if (enemyInfo != null && ScreenRectOf(enemyInfo.transform, out anchor) && anchor.Contains(pointer)) return HoverKind.Enemy;
            }

            return HoverKind.None;
        }

        /// <summary>루트 아래 켜진 렌더러 경계를 화면 픽셀 사각형으로 만든다(원점 왼쪽 아래). 카메라 뒤쪽 점은 건너뛴다.</summary>
        private bool ScreenRectOf(Transform root, out Rect rect)
        {
            rect = default;
            if (root == null) return false;
            root.GetComponentsInChildren<Renderer>(false, hoverRenderers);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var any = false;
            foreach (var renderer in hoverRenderers)
            {
                if (renderer == null || !renderer.enabled) continue;
                var bounds = renderer.bounds;
                for (var corner = 0; corner < 8; corner++)
                {
                    var world = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    var screen = cam.WorldToScreenPoint(world);
                    if (screen.z <= 0f) continue;
                    min = Vector2.Min(min, screen);
                    max = Vector2.Max(max, screen);
                    any = true;
                }
            }

            if (!any) return false;
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }
    }
}
