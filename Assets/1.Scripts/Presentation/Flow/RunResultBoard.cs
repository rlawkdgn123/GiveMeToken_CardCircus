using System;
using Game.App.Runs;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Flow
{
    /// <summary>
    /// 한 판이 끝났을 때(3챕터 클리어·사망) 마지막 화면 위에 세우는 결과판. 숫자는 런이 가진 값 그대로이고,
    /// 「다시 도전」(같은 시작 주사위로 새 판)과 「타이틀로」 중 하나를 고를 때 한 번만 콜백을 부른다.
    /// </summary>
    public sealed class RunResultBoard : MonoBehaviour
    {
        private const float HalfWidth = 5.2f;
        private const float HalfHeight = 3.3f;
        private static readonly Vector2 ButtonSize = new Vector2(3.4f, 0.85f);
        private static readonly Vector2 RetrySpot = new Vector2(-2f, -2.1f);
        private static readonly Vector2 TitleSpot = new Vector2(2f, -2.1f);

        private Camera cam;
        private Action retry;
        private Action title;
        private TMPro.TextMeshPro retryLabel;
        private TMPro.TextMeshPro titleLabel;

        public void Open(RunProgression run, Action onRetry, Action onTitle)
        {
            cam = Camera.main;
            retry = onRetry;
            title = onTitle;
            transform.SetParent(cam.transform, false);
            // 화면이 페이드아웃을 끝낸 뒤 열릴 수 있으므로(이벤트 결제 사망) 남은 덮개를 걷는다.
            var fade = cam.transform.Find("Fade");
            if (fade != null) fade.gameObject.SetActive(false);
            // 사망 때 붉게 짙어진 비네트가 결과판 글자를 덮지 않게 끈다. 새 판은 씬을 다시 열어 되돌아온다.
            var vignette = cam.transform.Find("Slot[Frame.Vignette]");
            if (vignette != null) vignette.gameObject.SetActive(false);

            var cleared = run.Phase == RunPhase.Cleared;
            PanelModels.Create(transform, "Board", new Vector2(HalfWidth * 2f, HalfHeight * 2f), Vector3.zero, ArtPalette.Soot);
            // 뒤에 남은 전투·상점 사물이 눌리지 않게 막는다.
            gameObject.AddComponent<BoxCollider>().size = new Vector3(60f, 40f, 0.05f);

            Label("Title", cleared ? UiText.Get("result.clear.title", "서커스 완주!") : UiText.Get("result.dead.title", "막이 내렸습니다"),
                2.2f, 5.4f, cleared ? ArtPalette.Candle : ArtPalette.Bone);
            Label("Line", cleared
                    ? UiText.Get("result.clear.line", "세 챕터의 보스를 모두 이겼습니다")
                    : UiText.Format("result.dead.line", "{0}번째 챕터에서 체력이 다했습니다", BigNumberFormat.ToText(Mathf.Max(1, run.ChapterOrder))),
                1.45f, 2.5f, ArtPalette.BoneDim);
            var y = 0.75f;
            Row(UiText.Get("result.chapters", "이긴 보스"), $"{run.ClearedChapters.Count} / {RunProgression.ChapterCount}", ref y);
            Row(UiText.Get("result.health", "남은 체력"), BigNumberFormat.ToText(run.Health.Sign > 0 ? run.Health : 0), ref y);
            Row(UiText.Get("result.deck", "덱"), UiText.Format("result.cards", "{0}장", BigNumberFormat.ToText(run.Deck.Count)), ref y);
            Row(UiText.Get("result.shops", "들른 상점"), UiText.Format("result.times", "{0}곳", BigNumberFormat.ToText(run.ShopVisits)), ref y);

            retryLabel = Button("Retry", UiText.Get("result.retry", "다시 도전"), RetrySpot, ArtPalette.Felt);
            titleLabel = Button("ToTitle", UiText.Get("result.title", "타이틀로"), TitleSpot, ArtPalette.Rail);
            PanelModels.AsScreenPanel(transform);
            PrimitiveFactory.Quad(transform, "Dim", new Vector2(60f, 40f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.8f), null, true), new Vector3(0f, 0f, 0.12f));
            Fit();
        }

        private void Row(string name, string value, ref float y)
        {
            var left = PrimitiveFactory.Text(transform, "Name", name, 2.6f, ArtPalette.BoneDim, new Vector3(-2.7f, y, -0.03f), false,
                TMPro.TextAlignmentOptions.Left);
            left.rectTransform.pivot = new Vector2(0f, 0.5f);
            var right = PrimitiveFactory.Text(transform, "Value", value, 2.8f, ArtPalette.Bone, new Vector3(2.7f, y, -0.03f), true,
                TMPro.TextAlignmentOptions.Right);
            right.rectTransform.pivot = new Vector2(1f, 0.5f);
            y -= 0.5f;
        }

        private void Label(string key, string text, float y, float size, Color color) =>
            PrimitiveFactory.Text(transform, key, text, size, color, new Vector3(0f, y, -0.03f), true);

        private TMPro.TextMeshPro Button(string key, string text, Vector2 spot, Color32 fill)
        {
            PanelModels.Create(transform, key, ButtonSize, new Vector3(spot.x, spot.y, -0.12f), fill);
            return PrimitiveFactory.Text(transform, key + "Label", text, 3.2f, ArtPalette.Bone, new Vector3(spot.x, spot.y, -0.16f), true);
        }

        private void Fit()
        {
            var distance = cam.nearClipPlane + 2f;
            transform.localPosition = Vector3.forward * distance;
            var halfHeight = distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            transform.localScale = Vector3.one * Mathf.Min(halfHeight / (HalfHeight + 0.6f), halfHeight * cam.aspect / (HalfWidth + 0.6f));
        }

        private void Update()
        {
            if (SettingsOverlay.Blocked || retry == null || cam == null || Mouse.current == null) return;
            Fit();
            var mouse = Mouse.current;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(transform.forward, transform.TransformPoint(new Vector3(0f, 0f, -0.12f)));
            if (!plane.Raycast(ray, out var depth)) return;
            Vector2 point = transform.InverseTransformPoint(ray.GetPoint(depth));
            var overRetry = Over(point, RetrySpot);
            var overTitle = Over(point, TitleSpot);
            retryLabel.color = overRetry ? ArtPalette.Candle : ArtPalette.Bone;
            titleLabel.color = overTitle ? ArtPalette.Candle : ArtPalette.Bone;
            if (!mouse.leftButton.wasPressedThisFrame || !(overRetry || overTitle)) return;
            var chosen = overRetry ? retry : title;
            retry = title = null;
            chosen();
        }

        private static bool Over(Vector2 point, Vector2 spot) =>
            Mathf.Abs(point.x - spot.x) <= ButtonSize.x * 0.5f && Mathf.Abs(point.y - spot.y) <= ButtonSize.y * 0.5f;
    }
}
