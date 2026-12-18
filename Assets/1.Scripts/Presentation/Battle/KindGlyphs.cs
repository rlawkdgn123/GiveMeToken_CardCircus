using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 공·수 종류 도형(ART_BIBLE §6.13). 공 = 칼날 삼각(위 방향), 수 = 방패(아래가 둥근 오각).
    /// 색만이 아니라 모양으로도 구분한다. 카드 주사위 칸(CardDieStripView)과 방어도 방패(BlockBadgeView)가 같은 모양을 쓴다.
    /// 도형은 z=0 평면의 단위 크기(±0.5)이고 앞면은 -Z를 향한다. 크기·색은 호출하는 쪽이 정한다.
    /// </summary>
    internal static class KindGlyphs
    {
        // 화면에서 시계 방향(앞면 -Z). 위 가장자리는 평평하고 아래는 둥근 방패.
        private static readonly Vector3[] ShieldOutline =
        {
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, 0f, 0f),
            new Vector3(0.42f, -0.22f, 0f), new Vector3(0.24f, -0.4f, 0f), new Vector3(0f, -0.5f, 0f),
            new Vector3(-0.24f, -0.4f, 0f), new Vector3(-0.42f, -0.22f, 0f), new Vector3(-0.5f, 0f, 0f)
        };

        /// <summary>공: 위로 뾰족한 칼날 삼각.</summary>
        public static GameObject Blade(Transform parent, string name, Color32 color, Vector3 localPosition, float size)
        {
            var part = ModelMesh.Part(parent, "KindBlade", MaterialLibrary.Unlit(color), m =>
                m.Triangle(new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, -0.5f, 0f)));
            Place(part, name, localPosition, size);
            return part;
        }

        /// <summary>수: 방패.</summary>
        public static GameObject Shield(Transform parent, string name, Color32 color, Vector3 localPosition, float size)
        {
            var part = ModelMesh.Part(parent, "KindShield", MaterialLibrary.Unlit(color), m =>
            {
                var center = new Vector3(0f, 0.05f, 0f);
                for (var i = 0; i < ShieldOutline.Length; i++)
                    m.Triangle(center, ShieldOutline[i], ShieldOutline[(i + 1) % ShieldOutline.Length]);
            });
            Place(part, name, localPosition, size);
            return part;
        }

        private static void Place(GameObject part, string name, Vector3 localPosition, float size)
        {
            part.name = name;
            part.transform.localPosition = localPosition;
            part.transform.localScale = new Vector3(size, size, 1f);
        }
    }
}
