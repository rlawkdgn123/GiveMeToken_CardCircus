using System;
using System.Globalization;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 레버리지 선택 간판(ART_BIBLE §6.12): 제목 / 큰 배율 「× 1.0」과 −·+ 버튼 / 범위 막대(정수 눈금, 현재 표식) /
    /// 설명 두 줄(호출 쪽이 코어 값으로 채움) / 「이 배율로 시작」. 범위·간격은 코어 값을 받기만 하고, 값은 그 간격으로만 움직인다.
    /// 입력은 호출 쪽이 레이캐스트 결과를 넘긴다(HandleClick). 취소 버튼은 없다(노드 확정 뒤 되돌리기 없음).
    /// </summary>
    public sealed class LeverageBoardView : MonoBehaviour
    {
        public const float Width = 5.55f;
        public const float Height = 2.38f;
        private const float BarWidth = 4.6f;
        private const float BarY = -0.25f;
        private Transform controls;
        private Transform outcome;
        private bool entering;
        public bool IsDragging { get; private set; }

        private int minimum;
        private int maximum;
        private int step;
        private TextMeshPro valueText;
        private TextMeshPro damageLine;
        private TextMeshPro rewardLine;
        private Transform marker;
        private Collider minusButton;
        private Collider plusButton;
        private Collider barHit;
        private Collider confirmButton;

        public int Tenths { get; private set; }

        /// <summary>값이 바뀔 때마다(같은 값으로 다시 맞추면 부르지 않음).</summary>
        public event Action<int> Changed;

        public static LeverageBoardView Create(Transform parent, Vector3 worldPosition, float pitchDegrees,
            int minimumTenths, int maximumTenths, int stepTenths, int initialTenths)
        {
            if (minimumTenths <= 0 || maximumTenths < minimumTenths || stepTenths <= 0)
                throw new ArgumentException("Leverage range must be positive and ascending.");

            var go = new GameObject("LeverageBoard");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPosition, Quaternion.Euler(pitchDegrees, 0f, 0f));
            var view = go.AddComponent<LeverageBoardView>();
            view.minimum = minimumTenths;
            view.maximum = maximumTenths;
            view.step = stepTenths;
            view.Build();
            view.Set(initialTenths, false);
            view.SlideIn();
            return view;
        }

        /// <summary>설명 두 줄(적 피해 배율, 승리 보상 미리보기). 숫자는 호출 쪽이 코어 값으로 만든다.</summary>
        public void SetLines(string damage, string reward)
        {
            damageLine.text = damage ?? string.Empty;
            rewardLine.text = reward ?? string.Empty;
        }

        /// <summary>간격 수만큼 옮긴다(키보드·휠). 범위 밖이면 끝에서 멈춘다.</summary>
        public void Nudge(int steps) => Set(Tenths + steps * step, true);

        /// <summary>이 간판의 버튼·막대를 눌렀으면 처리하고 true. 「이 배율로 시작」이면 confirmed = true.</summary>
        public bool HandleClick(RaycastHit hit, out bool confirmed)
        {
            confirmed = false;
            if (entering) return false;
            var collider = hit.collider;
            if (collider == null) return false;
            if (collider == minusButton) { Nudge(-1); return true; }
            if (collider == plusButton) { Nudge(1); return true; }
            if (collider == confirmButton) { confirmed = true; return true; }
            if (collider != barHit) return false;

            IsDragging = true;
            SetFromPoint(hit.point);
            return true;
        }

        // 막대 밖으로 손을 움직여도 손을 뗄 때까지 같은 평면 위의 가로 좌표를 추적한다.
        public void Drag(Ray ray, bool isPressed)
        {
            var plane = new Plane(controls.forward, barHit.transform.position);
            if (plane.Raycast(ray, out var distance)) SetFromPoint(ray.GetPoint(distance));
            IsDragging = isPressed;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) IsDragging = false;
        }

        private void SetFromPoint(Vector3 point)
        {
            var local = controls.InverseTransformPoint(point);
            var t = Mathf.Clamp01((local.x + BarWidth * 0.5f) / BarWidth);
            var stepsFromMin = Mathf.RoundToInt(t * (maximum - minimum) / step);
            Set(minimum + stepsFromMin * step, true);
        }

        /// <summary>「1.0」처럼 소수 한 자리로 적는다(코어 값 tenths를 그대로 옮겨 적을 뿐 계산하지 않는다).</summary>
        public static string Format(int tenths) =>
            (tenths / 10).ToString(CultureInfo.InvariantCulture) + "." + (tenths % 10).ToString(CultureInfo.InvariantCulture);

        private void Set(int tenths, bool notify)
        {
            var snapped = minimum + Mathf.RoundToInt((Mathf.Clamp(tenths, minimum, maximum) - minimum) / (float)step) * step;
            snapped = Mathf.Min(snapped, maximum);
            var changed = snapped != Tenths;
            Tenths = snapped;
            valueText.text = "× " + Format(Tenths);
            marker.localPosition = new Vector3(BarX(Tenths), BarY, -0.04f);
            if (notify && changed) Changed?.Invoke(Tenths);
        }

        private float BarX(int tenths) =>
            maximum == minimum ? 0f : -BarWidth * 0.5f + BarWidth * (tenths - minimum) / (float)(maximum - minimum);

        private void SlideIn()
        {
            entering = true;
            StartCoroutine(Tween.Run(0.34f, Ease.OutCubic, t =>
            {
                var x = Mathf.Lerp(15f, Width * 0.5f + 0.2f, t);
                controls.localPosition = new Vector3(-x, -0.94f, 0f);
                outcome.localPosition = new Vector3(x, -0.94f, 0f);
                if (t >= 1f) entering = false;
            }));
        }

        private void Build()
        {
            controls = PrimitiveFactory.Empty(transform, "Multiplier").transform;
            outcome = PrimitiveFactory.Empty(transform, "Stakes").transform;
            foreach (var panel in new[] {controls, outcome})
                PanelModels.Create(panel, "Board", new Vector2(Width, Height), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.12f);

            PrimitiveFactory.Text(controls, "Title", UiText.Get("battle.leverage.title", "레버리지"), 2f, ArtPalette.Mustard,
                new Vector3(0f, 0.85f, -0.03f), true);

            valueText = PrimitiveFactory.Text(controls, "Value", string.Empty, 4.7f, ArtPalette.Candle, new Vector3(0f, 0.35f, -0.03f), true);
            minusButton = Button(controls, "Minus", "−", new Vector3(-1.97f, 0.38f, 0f), new Vector2(0.65f, 0.5f), ArtPalette.Bone);
            plusButton = Button(controls, "Plus", "+", new Vector3(1.97f, 0.38f, 0f), new Vector2(0.65f, 0.5f), ArtPalette.Bone);

            // 범위 막대: Rail 띠 + 정수 배율 눈금·숫자 + Candle 표식. 띠를 누르면 가장 가까운 간격 값으로.
            var bar = PrimitiveFactory.Quad(controls, "Bar", new Vector2(BarWidth, 0.12f), MaterialLibrary.Unlit(ArtPalette.Rail),
                new Vector3(0f, BarY, -0.02f));
            var hitBox = PrimitiveFactory.Empty(controls, "BarHit", new Vector3(0f, BarY, -0.02f));
            var box = hitBox.AddComponent<BoxCollider>();
            box.size = new Vector3(BarWidth + 0.3f, 0.6f, 0.05f);
            barHit = box;
            for (var tick = (minimum + 9) / 10 * 10; tick <= maximum; tick += 10)
            {
                PrimitiveFactory.Quad(controls, "Tick", new Vector2(0.03f, 0.22f), MaterialLibrary.Unlit(ArtPalette.Mustard),
                    new Vector3(BarX(tick), BarY, -0.03f));
                PrimitiveFactory.Text(controls, "TickLabel", (tick / 10).ToString(CultureInfo.InvariantCulture), 1.5f, ArtPalette.BoneDim,
                    new Vector3(BarX(tick), BarY - 0.25f, -0.03f));
            }

            marker = PrimitiveFactory.Quad(controls, "Marker", new Vector2(0.16f, 0.32f), MaterialLibrary.Unlit(ArtPalette.Candle),
                new Vector3(0f, BarY, -0.04f)).transform;
            bar.name = "Bar";

            PrimitiveFactory.Text(controls, "Hint", "막대를 끌어 배율 조절", 1.6f, ArtPalette.Bone,
                new Vector3(0f, -0.85f, -0.03f), false);
            damageLine = Line("DamageLine", 0.68f);
            rewardLine = Line("RewardLine", 0.22f);
            confirmButton = Button(outcome, "Confirm", UiText.Get("battle.leverage.confirm", "이 배율로 시작"),
                new Vector3(0f, -0.54f, 0f), new Vector2(4.65f, 0.67f), ArtPalette.Mustard);
        }

        private TextMeshPro Line(string name, float y)
        {
            var line = PrimitiveFactory.Text(outcome, name, string.Empty, 2f, ArtPalette.Bone,
                new Vector3(-Width * 0.5f + 0.3f, y, -0.03f), false, TextAlignmentOptions.Left);
            line.rectTransform.pivot = new Vector2(0f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(Width - 0.6f, 0.3f);
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.enableAutoSizing = true;
            line.fontSizeMin = 1.25f;
            line.fontSizeMax = 2f;
            return line;
        }

        private Collider Button(Transform panel, string name, string label, Vector3 localPosition, Vector2 size, Color32 color)
        {
            var board = PanelModels.Create(panel, name, size, localPosition + new Vector3(0f, 0f, 0.005f), ArtPalette.Rail, 0.06f);
            PrimitiveFactory.Text(panel, name + "Label", label, size.y * 4.4f, color, localPosition + new Vector3(0f, 0f, -0.04f), true);
            return board.AddComponent<BoxCollider>(); // 간판 루트 localScale이 크기라 단위 상자가 간판을 덮는다
        }
    }
}
