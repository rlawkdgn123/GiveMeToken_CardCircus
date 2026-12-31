// 임시 시험 패널(T114, 총괄 결정 2026-12-16). 화면이 아직 없는 단계(이벤트 선택·이벤트/보스 보상)를 흐름이 대신 처리할 때,
// 무엇을 하는지 보여 주고 확인을 받는 IMGUI 패널이다. 지울 수 있게 이 파일 하나와 GameFlow의 「임시 단계」 블록만 걷어 내면 된다.
//
// 제거 조건(DESIGN_DECISIONS T114):
//  (1) 이벤트 선택지 안내(「이벤트 화면 미연결」)는 Event 씬이 빌드 설정에 등록되고 이벤트 화면의 선택·보상 콜백이 코어에 연결되면 없앤다.
//  (2) 자동 보상의 카드·개조는 이벤트 보상 화면(T108 카드 목록 선택 포함)이 연결되면, 혁신은 보스 보상 화면(T45)이 연결되면 각각 없앤다.
//  (3) 이 패널의 안내 한 줄은 (1)(2)가 모두 없어지면 없앤다.
using System;
using UnityEngine;

namespace Game.Presentation.Flow
{
    /// <summary>GameFlow 오브젝트에 붙어 씬이 바뀌어도 남는다. 확인 패널 하나와 위쪽 안내 한 줄을 그린다.</summary>
    public sealed class TemporaryStepPanel : MonoBehaviour
    {
        private const float DesignHeight = 720f;
        private string title;
        private string line;
        private string button;
        private Action onConfirm;
        private string notice;
        private float noticeUntil;
        private GUIStyle titleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle noticeStyle;
        private GUIStyle buttonStyle;

        /// <summary>확인 버튼을 기다리는 중인가.</summary>
        public bool IsWaiting => onConfirm != null;

        /// <summary>제목·한 줄 설명·버튼을 보이고, 누르면(또는 Enter) 패널을 닫고 onConfirm을 부른다.</summary>
        public void Confirm(string panelTitle, string description, string buttonText, Action confirmed)
        {
            title = panelTitle;
            line = description;
            button = buttonText;
            onConfirm = confirmed ?? throw new ArgumentNullException(nameof(confirmed));
        }

        /// <summary>화면 위쪽에 안내 한 줄을 seconds초 동안 띄운다(씬이 바뀌어도 남는다).</summary>
        public void Notice(string text, float seconds = 5f)
        {
            notice = text;
            noticeUntil = Time.realtimeSinceStartup + seconds;
        }

        /// <summary>확인 대기와 안내를 모두 지운다(타이틀로 돌아갈 때).</summary>
        public void Hide()
        {
            onConfirm = null;
            notice = null;
        }

        private void Confirmed()
        {
            var action = onConfirm;
            onConfirm = null;
            action?.Invoke();
        }

        private void OnGUI()
        {
            bool showNotice = !string.IsNullOrEmpty(notice) && Time.realtimeSinceStartup < noticeUntil;
            if (!IsWaiting && !showNotice)
                return;

            float scale = Screen.height / DesignHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            EnsureStyles();

            if (showNotice)
                GUI.Box(new Rect(width * 0.5f - 360f, 12f, 720f, 34f), notice, noticeStyle);

            if (!IsWaiting)
                return;

            var panel = new Rect(width * 0.5f - 330f, height * 0.5f - 130f, 660f, 260f);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 34f), title, titleStyle);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 56f, panel.width - 40f, 120f), line, bodyStyle);
            bool enter = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if (GUI.Button(new Rect(panel.center.x - 80f, panel.yMax - 62f, 160f, 44f), button, buttonStyle) || enter)
            {
                if (enter) Event.current.Use();
                Confirmed();
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true, alignment = TextAnchor.UpperLeft };
            noticeStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20 };
        }
    }
}
