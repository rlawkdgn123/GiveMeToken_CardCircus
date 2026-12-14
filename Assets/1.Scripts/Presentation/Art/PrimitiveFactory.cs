using TMPro;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 임시 아트용 기본 도형·월드 텍스트 생성 헬퍼. 모든 임시 사물은 이 헬퍼로 만든다(도형 + 단색/그라디언트 + 텍스트).
    /// 도형은 기본 메시를 쓰고 콜라이더는 입력이 필요한 사물에만 따로 붙인다(기본 제거).
    /// 좌표계: 테이블 평면은 XZ, 위쪽이 +Y. 세움 사물의 앞면은 -Z(카메라 쪽)를 본다.
    /// </summary>
    public static class PrimitiveFactory
    {
        public static GameObject Quad(Transform parent, string name, Vector2 size, Material material,
            Vector3 localPosition = default, bool facingUp = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Setup(go, parent, name, localPosition);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            // 기본 쿼드는 -Z를 향한 면이 보인다. 테이블 위에 눕히려면 X축 90° 회전해 위를 보게 한다.
            if (facingUp) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Paint(go, material);
            return go;
        }

        public static GameObject Cube(Transform parent, string name, Vector3 size, Material material,
            Vector3 localPosition = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Setup(go, parent, name, localPosition);
            go.transform.localScale = size;
            Paint(go, material);
            return go;
        }

        /// <summary>세운 원기둥. diameter는 지름, height는 전체 높이.</summary>
        public static GameObject Cylinder(Transform parent, string name, float diameter, float height, Material material,
            Vector3 localPosition = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Setup(go, parent, name, localPosition);
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter); // 기본 실린더 높이 = 2
            Paint(go, material);
            return go;
        }

        public static GameObject Sphere(Transform parent, string name, float diameter, Material material,
            Vector3 localPosition = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Setup(go, parent, name, localPosition);
            go.transform.localScale = Vector3.one * diameter;
            Paint(go, material);
            return go;
        }

        public static GameObject Empty(Transform parent, string name, Vector3 localPosition = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go;
        }

        /// <summary>
        /// 월드 공간 텍스트(TextMeshPro). fontSize는 월드 단위 기준 글자 높이가 아니라 TMP 글꼴 크기이므로
        /// TMP 월드 텍스트는 글자 높이가 대략 fontSize × 0.1 월드 단위이므로 원하는 높이 × 10을 넘긴다. 글꼴은 TMP 기본(Noto Sans KR)을 따른다.
        /// </summary>
        public static TextMeshPro Text(Transform parent, string name, string text, float fontSize, Color color,
            Vector3 localPosition = default, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.rectTransform.sizeDelta = new Vector2(10f, 2f);
            return tmp;
        }

        private static void Setup(GameObject go, Transform parent, string name, Vector3 localPosition)
        {
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Object.Destroy(collider);
                else Object.DestroyImmediate(collider);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
        }

        private static void Paint(GameObject go, Material material)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
    }
}
