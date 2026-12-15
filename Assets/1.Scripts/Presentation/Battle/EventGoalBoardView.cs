using System.Collections.Generic;
using Game.Core.Events;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 이벤트 전투 목표 간판(ART_BIBLE §6.8): 테이블 왼쪽 뒤 모서리에 떠 있는 두께 있는 간판(§5 UI 패널 3D 규칙).
    /// 제목 줄 + 목표 줄마다 상태 표식(미정 = BoneDim 빈 원, 달성 = Candle 채운 원, 실패 확정 = Blood ×)과 진행 값 + 체력 복원 안내 줄.
    /// 값과 판정은 코어 EventGoalProgress 그대로 쓰고 화면은 계산하지 않는다. 이벤트 전투가 아니면(null) 숨긴다.
    /// </summary>
    public sealed class EventGoalBoardView : MonoBehaviour
    {
        private const float Width = 3.6f;
        private const float LineHeight = 0.27f;
        private const float FontSize = 2.0f;
        private const float MarkerSize = 0.16f;

        private Transform board;
        private Transform rows;
        private TextMeshPro title;
        private TextMeshPro note;

        public static EventGoalBoardView Create(Transform parent, Vector3 worldPosition, float pitchDegrees)
        {
            var go = new GameObject("EventGoalBoard");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPosition, Quaternion.Euler(pitchDegrees, 0f, 0f));
            var view = go.AddComponent<EventGoalBoardView>();
            view.Build();
            go.SetActive(false);
            return view;
        }

        private void Build()
        {
            board = PanelModels.Create(transform, "Board", new Vector2(Width, 1f), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.08f).transform;
            title = PrimitiveFactory.Text(transform, "Title", UiText.Get("battle.event.goals", "이벤트 목표"), FontSize, ArtPalette.Mustard,
                Vector3.zero, true);
            note = PrimitiveFactory.Text(transform, "RestoreNote", UiText.Get("battle.event.restoreNote", "이벤트 전투: 승리하면 체력 복원"),
                FontSize * 0.8f, ArtPalette.BoneDim, Vector3.zero);
            rows = PrimitiveFactory.Empty(transform, "Rows").transform;
        }

        /// <summary>코어 목표 목록을 그대로 그린다. null이면(이벤트 전투 아님) 간판을 숨긴다.</summary>
        public void Show(IReadOnlyList<EventGoalProgress> goals)
        {
            if (goals == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            for (var i = rows.childCount - 1; i >= 0; i--) Destroy(rows.GetChild(i).gameObject);

            var lineCount = goals.Count + 2; // 제목 + 목표들 + 안내 줄
            var height = lineCount * LineHeight + 0.2f;
            board.localScale = new Vector3(Width, height, board.localScale.z);
            var top = height * 0.5f - 0.1f - LineHeight * 0.5f;
            title.transform.localPosition = new Vector3(0f, top, -0.01f);

            for (var i = 0; i < goals.Count; i++)
            {
                var y = top - LineHeight * (i + 1);
                var row = PrimitiveFactory.Empty(rows, $"Goal{i}", new Vector3(0f, y, -0.01f)).transform;
                BuildMarker(row, goals[i].Status, new Vector3(-Width * 0.5f + 0.25f, 0f, 0f));
                var text = PrimitiveFactory.Text(row, "Text", Line(goals[i]), FontSize, LineColor(goals[i].Status),
                    new Vector3(-Width * 0.5f + 0.45f, 0f, 0f), false, TextAlignmentOptions.Left);
                text.rectTransform.pivot = new Vector2(0f, 0.5f);
            }

            note.transform.localPosition = new Vector3(0f, top - LineHeight * (goals.Count + 1), -0.01f);
        }

        /// <summary>목표 문구 + 진행 값(예: 「카드 4장 이내  2/4」). 숫자는 코어 Limit·Current 그대로.</summary>
        private static string Line(EventGoalProgress goal)
        {
            string label;
            if (goal.IsCardGoal)
                label = UiText.Format("battle.event.goal.cards", "카드 {0}장 이내", Number(goal.Limit));
            else if (goal.IsDamageGoal && goal.Limit.HasValue && goal.Limit.Value.IsZero)
                label = UiText.Get("battle.event.goal.noDamage", "받은 피해 0");
            else if (goal.IsDamageGoal)
                label = UiText.Format("battle.event.goal.damage", "받은 피해 {0} 이하", Number(goal.Limit));
            else
                label = UiText.Get("battle.event.goal.overkill", "오버킬");

            if (!goal.Current.HasValue || !goal.Limit.HasValue) return label;
            return label + "  " + UiText.Format("battle.event.goal.progress", "{0}/{1}", Number(goal.Current), Number(goal.Limit));
        }

        private static string Number(System.Numerics.BigInteger? value) =>
            value.HasValue ? BigNumberFormat.ToText(value.Value) : string.Empty;

        private static Color LineColor(EventGoalStatus status) => status switch
        {
            EventGoalStatus.Met => ArtPalette.Candle,
            EventGoalStatus.Failed => ArtPalette.Blood,
            _ => ArtPalette.Bone
        };

        /// <summary>상태 표식: 색만으로 구분하지 않게 모양도 다르다(빈 원 / 채운 원 / ×).</summary>
        private static void BuildMarker(Transform row, EventGoalStatus status, Vector3 position)
        {
            if (status == EventGoalStatus.Failed)
            {
                PrimitiveFactory.Text(row, "Failed", "×", FontSize * 1.3f, ArtPalette.Blood, position, true);
                return;
            }

            var facing = Quaternion.Euler(90f, 0f, 0f); // 원기둥 축을 간판 앞(-Z)으로
            var color = status == EventGoalStatus.Met ? ArtPalette.Candle : ArtPalette.BoneDim;
            var disc = PrimitiveFactory.Cylinder(row, "Marker", MarkerSize, 0.01f, MaterialLibrary.Unlit(color), position);
            disc.transform.localRotation = facing;
            if (status == EventGoalStatus.Pending)
            {
                var hole = PrimitiveFactory.Cylinder(row, "MarkerHole", MarkerSize * 0.6f, 0.01f, MaterialLibrary.Unlit(ArtPalette.Soot),
                    position + new Vector3(0f, 0f, -0.006f));
                hole.transform.localRotation = facing;
            }
        }
    }
}
