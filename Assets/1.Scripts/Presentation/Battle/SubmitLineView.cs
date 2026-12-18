using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 제출선(ART_BIBLE §6.14.4): 끌기를 시작하면 내 주사위 줄 앞 가장자리에 나타나는 Mustard 점선(테이블 폭 70%).
    /// 카드가 선을 넘으면 Candle로 밝아진다. 테이블 천 위 0.02에 얇은 쿼드 조각으로 만든다.
    /// </summary>
    public sealed class SubmitLineView : MonoBehaviour
    {
        private const float DashLength = 0.42f;
        private const float DashGap = 0.3f;
        private const float DashThickness = 0.07f;
        private const float Height = 0.02f;

        private readonly System.Collections.Generic.List<Renderer> dashes = new System.Collections.Generic.List<Renderer>();
        private Material normal;
        private Material lit;
        private bool isLit;

        public float Z { get; private set; }
        public bool IsVisible => gameObject.activeSelf;

        public static SubmitLineView Create(Transform parent, float z, float width)
        {
            var root = PrimitiveFactory.Empty(parent, "SubmitLine", new Vector3(0f, Height, z));
            var view = root.AddComponent<SubmitLineView>();
            view.Z = z;
            view.normal = MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Mustard, 0.9f), transparent: true);
            view.lit = MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Candle, 1f), transparent: true);

            var pitch = DashLength + DashGap;
            var count = Mathf.Max(1, Mathf.FloorToInt((width + DashGap) / pitch));
            var start = -(count * pitch - DashGap) * 0.5f + DashLength * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var dash = PrimitiveFactory.Quad(root.transform, "Dash" + i, new Vector2(DashLength, DashThickness), view.normal,
                    new Vector3(start + i * pitch, 0f, 0f), facingUp: true);
                var renderer = dash.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                view.dashes.Add(renderer);
            }

            root.SetActive(false);
            return view;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf == visible) return;
            gameObject.SetActive(visible);
            if (!visible) SetLit(false);
        }

        /// <summary>카드가 선을 넘었는가(Candle)·아닌가(Mustard).</summary>
        public void SetLit(bool value)
        {
            if (isLit == value) return;
            isLit = value;
            foreach (var dash in dashes) dash.sharedMaterial = value ? lit : normal;
        }
    }
}
