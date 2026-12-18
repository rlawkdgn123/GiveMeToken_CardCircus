using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 전투 사망 경고 확인 간판(ART_BIBLE §6.11·§6.14.4, T124): 결제하면 죽는 카드를 제출선 위에 놓았을 때 띄운다.
    /// 3D 간판(PanelModels) 위에 경고 줄과 「계속」(Blood)·「취소」(Bone) 버튼. 키는 상점·이벤트와 같은 공통 키
    /// warning.fatal.line·continue·cancel. 공용화(EventScreen·상점과 합치기)는 하지 않았다 — 이 클래스는 전투 전용이다.
    /// 결제·제출은 호출하는 쪽이 한다. 이 간판은 어느 버튼을 눌렀는지만 알려 준다.
    /// </summary>
    public sealed class FatalConfirmBoardView : MonoBehaviour
    {
        private Collider continueButton;
        private Collider cancelButton;

        public static FatalConfirmBoardView Create(Transform parent, Vector3 worldPosition, float pitchDegrees)
        {
            var root = PrimitiveFactory.Empty(parent, "FatalConfirm");
            root.transform.position = worldPosition;
            root.transform.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            var view = root.AddComponent<FatalConfirmBoardView>();

            PanelModels.Create(root.transform, "FatalBoard", new Vector2(4.8f, 1.75f), new Vector3(0f, 0f, 0.01f), ArtPalette.Soot, 0.1f);
            var line = PrimitiveFactory.Text(root.transform, "FatalLine",
                UiText.Get("warning.fatal.line", "체력이 0 이하가 되어 사망합니다"), 2.3f, ArtPalette.Blood, new Vector3(0f, 0.4f, -0.03f), true);
            line.ForceMeshUpdate();
            if (line.preferredWidth > 4.2f)
            {
                line.fontSize *= 4.2f / line.preferredWidth;
            }

            view.continueButton = Button(root.transform, "Continue", UiText.Get("warning.fatal.continue", "계속"),
                ArtPalette.Blood, new Vector3(-1.1f, -0.45f, 0f));
            view.cancelButton = Button(root.transform, "Cancel", UiText.Get("warning.fatal.cancel", "취소"),
                ArtPalette.Bone, new Vector3(1.1f, -0.45f, 0f));
            return view;
        }

        /// <summary>이 간판의 버튼을 눌렀으면 true. 「계속」이면 proceed = true, 「취소」면 false.</summary>
        public bool TryHit(RaycastHit hit, out bool proceed)
        {
            proceed = false;
            if (hit.collider == continueButton)
            {
                proceed = true;
                return true;
            }

            return hit.collider == cancelButton;
        }

        private static Collider Button(Transform parent, string name, string text, Color32 color, Vector3 localPosition)
        {
            var board = PanelModels.Create(parent, name, new Vector2(1.5f, 0.56f), localPosition + new Vector3(0f, 0f, 0.01f),
                ArtPalette.Rail, 0.07f);
            PrimitiveFactory.Text(parent, name + "Label", text, 2.2f, color, localPosition + new Vector3(0f, 0f, -0.04f), true);
            return board.AddComponent<BoxCollider>(); // 간판 루트 localScale이 크기라 단위 상자가 간판을 덮는다
        }
    }
}
