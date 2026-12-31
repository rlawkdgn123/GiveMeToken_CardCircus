using System;
using Game.App.Runs;
using Game.Presentation.Art;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Flow
{
    /// <summary>보스전 카메라 앞에 세우는 3D 보상판. 후보를 고른 뒤 확정할 때만 진행 명령을 보낸다.</summary>
    public sealed class BossRewardBoard : MonoBehaviour
    {
        private Camera cam;
        private Action<string> confirm;
        private RunProgression run;
        private Transform[] choices;
        private int selected = -1;
        private TMPro.TextMeshPro prompt;
        private static readonly Rect ConfirmArea = new Rect(-2.0f, -2.65f, 4f, 0.85f);

        public void Open(RunProgression current, Action<string> onConfirmed)
        {
            cam = Camera.main;
            run = current;
            confirm = onConfirmed;
            transform.SetParent(cam.transform, false);
            Fit();
            PanelModels.Create(transform, "Rewards", new Vector2(12f, 6.6f), Vector3.zero, ArtPalette.Soot);
            // 뒤에 남은 더미·손패가 눌리지 않게 막는다.
            gameObject.AddComponent<BoxCollider>().size = new Vector3(60f, 40f, 0.05f);
            Label(transform, "Title", "보스 격파", 2.25f, 4.6f, 9f, ArtPalette.Candle);
            Label(transform, "Granted", $"체력 +{run.LastBossHealthReward}     기본 카드 +{run.BossFaceReward}     재굴림 +{run.BossRerollReward}회",
                1.57f, 2.7f, 10f, ArtPalette.Bone);

            choices = new Transform[run.InnovationChoices.Count];
            Label(transform, "Instruction", choices.Length == 0 ? "보상을 받았습니다" : "이번 판에 적용할 혁신을 하나 고르세요  ·  시험 목록",
                0.92f, 2.25f, 10f, ArtPalette.BoneDim);
            for (int i = 0; i < choices.Length; i++)
            {
                var offer = run.InnovationChoices[i];
                var holder = PrimitiveFactory.Empty(transform, "Choice-" + offer.Id,
                    new Vector3(Center(i), -0.43f, -0.12f)).transform;
                choices[i] = holder;
                PanelModels.Create(holder, "Face", new Vector2(3.26f, 1.95f), Vector3.zero, ArtPalette.Rail);
                Label(holder, "Name", offer.Name, 0.43f, 2.95f, 2.85f, ArtPalette.Candle);
                Label(holder, "Effect", offer.Description, -0.25f, 2.35f, 2.88f, ArtPalette.Bone);
            }

            PanelModels.Create(transform, "Confirm", ConfirmArea.size, new Vector3(0, ConfirmArea.center.y, -0.12f), ArtPalette.Felt);
            prompt = Label(transform, "Prompt", choices.Length == 0 ? "계속" : "혁신 선택", ConfirmArea.center.y,
                2.7f, 3.55f, ArtPalette.Bone, -0.16f);
            PanelModels.AsScreenPanel(transform);
            // 뒤에 남은 승리 간판·전투판이 비쳐 보이지 않게 덮는다.
            PrimitiveFactory.Quad(transform, "Dim", new Vector2(60f, 40f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.9f), null, true), new Vector3(0f, 0f, 0.12f));
        }

        private static TMPro.TextMeshPro Label(Transform parent, string key, string text, float y, float size,
            float width, Color color, float z = -0.025f)
        {
            var label = PrimitiveFactory.Text(parent, key, text, size, color, new Vector3(0f, y, z), true);
            label.rectTransform.sizeDelta = new Vector2(width, 0.77f);
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = 1.2f;
            return label;
        }

        private void Fit()
        {
            float distance = cam.nearClipPlane + 2f;
            transform.localPosition = Vector3.forward * distance;
            var corner = cam.ViewportToWorldPoint(new Vector3(1f, 1f, distance)) - transform.position;
            float scale = Mathf.Min(Vector3.Dot(corner, cam.transform.right) / 6.6f,
                Vector3.Dot(corner, cam.transform.up) / 3.7f);
            transform.localScale = Vector3.one * scale;
        }

        private float Center(int i) => (i - (choices.Length - 1) * 0.5f) * 3.48f;

        private void Update()
        {
            if(SettingsOverlay.Blocked)return;
            if (confirm == null || cam == null || Mouse.current == null) return;
            Fit();
            var mouse = Mouse.current;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(transform.forward, transform.TransformPoint(new Vector3(0, 0, -0.12f)));
            if (!plane.Raycast(ray, out float depth)) return;
            Vector2 point = transform.InverseTransformPoint(ray.GetPoint(depth));
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            for (int i = 0; i < choices.Length; i++)
            {
                bool over = Mathf.Abs(point.x - Center(i)) <= 1.63f && Mathf.Abs(point.y + 0.43f) <= 0.975f;
                if (over && pressed)
                {
                    selected = i;
                    prompt.text = run.InnovationChoices[i].Name + " 확정";
                }
                choices[i].localScale = Vector3.one * (i == selected ? 1.06f : over ? 1.03f : 1f);
            }
            bool ready = selected >= 0 || choices.Length == 0;
            prompt.color = !ready ? ArtPalette.BoneDim : ConfirmArea.Contains(point) ? ArtPalette.Candle : ArtPalette.Bone;
            if (!ready || !pressed || !ConfirmArea.Contains(point)) return;
            var callback = confirm;
            confirm = null;
            callback(selected < 0 ? null : run.InnovationChoices[selected].Id);
        }
    }
}
