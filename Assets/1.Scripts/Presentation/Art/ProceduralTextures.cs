using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 절차적 텍스처 생성(단색·그라디언트·노이즈·비네트). 같은 인자는 같은 결과(결정적)이며 생성물은 캐시한다.
    /// 텍스처는 에디터에 저장되지 않는 런타임 객체다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ProceduralTextures
    {
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> Cache =
            new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>위가 top, 아래가 bottom인 세로 그라디언트.</summary>
        public static Texture2D VerticalGradient(Color32 top, Color32 bottom, int width = 4, int height = 64)
        {
            var key = $"vg:{Hex(top)}:{Hex(bottom)}:{width}x{height}";
            return GetOrCreate(key, () =>
            {
                var pixels = new Color32[width * height];
                for (var y = 0; y < height; y++)
                {
                    var t = height <= 1 ? 0f : y / (float)(height - 1); // y=0이 아래
                    var c = Color32.Lerp(bottom, top, t);
                    for (var x = 0; x < width; x++) pixels[y * width + x] = c;
                }

                return Build(width, height, pixels, TextureWrapMode.Clamp);
            });
        }

        /// <summary>가운데가 center, 가장자리가 edge인 방사형 그라디언트(스포트라이트 천 표현).</summary>
        public static Texture2D Radial(Color32 center, Color32 edge, int size = 128, float power = 1.5f, float grain = 0f)
        {
            var key = $"rad:{Hex(center)}:{Hex(edge)}:{size}:{power:0.##}:{grain:0.###}";
            return GetOrCreate(key, () =>
            {
                var pixels = new Color32[size * size];
                var half = (size - 1) * 0.5f;
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = (x - half) / half;
                        var dy = (y - half) / half;
                        var d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                        var color = Color32.Lerp(center, edge, Mathf.Pow(d, power));
                        if (grain > 0f)
                            color = ArtPalette.Darken(color, grain * Hash01(x, y, 23));
                        pixels[y * size + x] = color;
                    }
                }

                return Build(size, size, pixels, TextureWrapMode.Clamp);
            });
        }

        /// <summary>결정적 해시 노이즈. 천·종이 결 표현용으로 기본 색에 곱해 쓴다(회색조, 평균 약 0.9).</summary>
        public static Texture2D Noise(int seed, int size = 64, float strength = 0.18f)
        {
            var key = $"noise:{seed}:{size}:{strength:0.###}";
            return GetOrCreate(key, () =>
            {
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var n = Hash01(x, y, seed);
                        var v = 1f - strength + n * strength;
                        var b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                        pixels[y * size + x] = new Color32(b, b, b, 255);
                    }
                }

                return Build(size, size, pixels, TextureWrapMode.Repeat);
            });
        }

        /// <summary>가장자리가 어두워지는 알파 비네트(중앙 투명, 가장자리 color).</summary>
        public static Texture2D Vignette(Color32 color, int size = 128, float inner = 0.45f)
        {
            var key = $"vig:{Hex(color)}:{size}:{inner:0.##}";
            return GetOrCreate(key, () =>
            {
                var pixels = new Color32[size * size];
                var half = (size - 1) * 0.5f;
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = (x - half) / half;
                        var dy = (y - half) / half;
                        var d = Mathf.Sqrt(dx * dx + dy * dy);
                        var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, 1.2f, d));
                        pixels[y * size + x] = new Color32(color.r, color.g, color.b, (byte)(a * color.a));
                    }
                }

                return Build(size, size, pixels, TextureWrapMode.Clamp);
            });
        }

        /// <summary>테스트·장면 전환용: 캐시를 비운다(생성한 텍스처 파괴).</summary>
        public static void ClearCache()
        {
            foreach (var texture in Cache.Values)
            {
                if (texture == null) continue;
                if (Application.isPlaying) Object.Destroy(texture);
                else Object.DestroyImmediate(texture);
            }

            Cache.Clear();
        }

        private static Texture2D GetOrCreate(string key, System.Func<Texture2D> create)
        {
            if (Cache.TryGetValue(key, out var existing) && existing != null) return existing;
            var texture = create();
            texture.name = key;
            Cache[key] = texture;
            return texture;
        }

        private static Texture2D Build(int width, int height, Color32[] pixels, TextureWrapMode wrap)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static string Hex(Color32 c) => $"{c.r:X2}{c.g:X2}{c.b:X2}{c.a:X2}";

        /// <summary>정수 좌표 해시 → 0~1. 같은 입력은 항상 같은 값.</summary>
        public static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                var h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
