using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 임시 아트용 재질 캐시. URP Lit(조명 받는 사물)과 URP Unlit(글자 바탕·간판 면)을 쓴다.
    /// 광택은 낮게(smoothness ≤ 0.3), 금속 장식만 0.5까지(ART_BIBLE §4).
    /// 주의: Shader.Find는 빌드에서 셰이더가 제거될 수 있으므로 URP 셰이더를 Always Included Shaders에 넣어야 한다(프로그래밍 확인 항목).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class MaterialLibrary
    {
        private const string LitShader = "Universal Render Pipeline/Lit";
        private const string UnlitShader = "Universal Render Pipeline/Unlit";

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Shader configuredLit;
        private static Shader configuredUnlit;

        /// <summary>
        /// 카탈로그에 직접 참조로 걸린 셰이더를 쓰도록 한다(플레이어 빌드 스트리핑 방지).
        /// 참조가 없으면 Shader.Find로 대신한다(에디터에서는 동작). 화면 진입점이 시작할 때 한 번 부른다.
        /// </summary>
        public static void Configure(ArtSlotCatalog catalog)
        {
            if (catalog == null) return;
            configuredLit = catalog.LitShader != null ? catalog.LitShader : configuredLit;
            configuredUnlit = catalog.UnlitShader != null ? catalog.UnlitShader : configuredUnlit;
        }

        public static Material Lit(Color32 color, float smoothness = 0.2f, Texture mainTexture = null, bool transparent = false) =>
            Get("lit", LitShader, color, smoothness, mainTexture, transparent);

        public static Material Unlit(Color32 color, Texture mainTexture = null, bool transparent = false) =>
            Get("unlit", UnlitShader, color, 0f, mainTexture, transparent);

        public static void ClearCache()
        {
            foreach (var material in Cache.Values)
            {
                if (material == null) continue;
                if (Application.isPlaying) Object.Destroy(material);
                else Object.DestroyImmediate(material);
            }

            Cache.Clear();
        }

        private static Material Get(string kind, string shaderName, Color32 color, float smoothness, Texture texture,
            bool transparent)
        {
            var key = $"{kind}:{color.r:X2}{color.g:X2}{color.b:X2}{color.a:X2}:{smoothness:0.##}:" +
                      $"{(texture != null ? texture.GetEntityId().ToString() : "0")}:{transparent}";
            if (Cache.TryGetValue(key, out var existing) && existing != null) return existing;

            var configured = shaderName == LitShader ? configuredLit : configuredUnlit;
            var shader = configured != null ? configured : (Shader.Find(shaderName) ?? Shader.Find("Sprites/Default"));
            var material = new Material(shader) { name = key, hideFlags = HideFlags.HideAndDontSave };
            var c = (Color)color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
            if (material.HasProperty("_Color")) material.SetColor("_Color", c);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (texture != null)
            {
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            }

            if (transparent) MakeTransparent(material);
            Cache[key] = material;
            return material;
        }

        private static void MakeTransparent(Material material)
        {
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
