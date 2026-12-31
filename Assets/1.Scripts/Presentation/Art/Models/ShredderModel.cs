using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 카드 파쇄기 임시 모형(ART_BIBLE §6.6). 바닥 중심이 원점이고 실제 크기(폭 1.6·높이 0.72·깊이 0.95)로 만든다.
    /// 앞(-Z)이 경사진 몸통, 윗면 투입구와 톱니 롤러 두 개, 오른쪽 손잡이, 앞쪽 배출구와 종이 띠로 이루어진다.
    /// 화면은 이름이 <see cref="RollerName"/>인 자식을 X축으로, <see cref="CrankName"/>을 X축으로 돌려 갈리는 연출을 한다.
    /// </summary>
    public static class ShredderModel
    {
        public const string RollerName = "Roller";
        public const string CrankName = "Crank";
        public const float Width = 1.6f;
        public const float Height = 0.72f;
        /// <summary>투입구 중심(몸통 로컬).</summary>
        public static readonly Vector3 Feed = new Vector3(0f, Height, 0.2f);

        public static GameObject Build(ArtSlot slot, Color32 paint)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Shredder").transform;
            var body = MaterialLibrary.Lit(paint, 0.35f);
            var brass = MaterialLibrary.Lit(ArtPalette.Mustard, 0.5f);
            var dark = MaterialLibrary.Unlit(ArtPalette.Ink);
            var paper = MaterialLibrary.Lit(ArtPalette.Bone, 0.05f);

            PrimitiveFactory.Cube(root, "Plinth", new Vector3(Width + 0.12f, 0.07f, 1.06f), brass, new Vector3(0f, 0.035f, 0f));
            ModelMesh.Part(root, "ShredderBody", body, Body);

            // 윗면 투입구 테두리·구멍·롤러
            PrimitiveFactory.Cube(root, "FeedRim", new Vector3(1.36f, 0.05f, 0.44f), brass, new Vector3(0f, Height, Feed.z));
            PrimitiveFactory.Cube(root, "FeedHole", new Vector3(1.24f, 0.02f, 0.32f), dark, new Vector3(0f, Height + 0.022f, Feed.z));
            Roller(root, -0.085f);
            Roller(root, 0.085f);

            // 앞 경사면 배출구와 매달린 종이 띠
            var slope = PrimitiveFactory.Empty(root, "Outlet", new Vector3(0f, 0.31f, -0.415f)).transform;
            slope.localRotation = Quaternion.Euler(27f, 0f, 0f);
            PrimitiveFactory.Cube(slope, "OutletRim", new Vector3(1.24f, 0.3f, 0.03f), brass);
            PrimitiveFactory.Cube(slope, "OutletHole", new Vector3(1.14f, 0.2f, 0.03f), dark, new Vector3(0f, 0f, -0.006f));
            for (var i = 0; i < 9; i++)
            {
                var length = 0.2f + 0.07f * ((i * 5) % 4);
                var strip = PrimitiveFactory.Cube(slope, "Strip", new Vector3(0.07f, length, 0.008f), paper,
                    new Vector3((i - 4) * 0.115f, -length * 0.5f + 0.04f, -0.03f));
                strip.transform.localRotation = Quaternion.Euler(0f, 0f, (i * 7) % 5 * 3f - 6f);
            }

            // 오른쪽 손잡이
            PrimitiveFactory.Cylinder(root, "CrankHub", 0.24f, 0.1f, brass, new Vector3(Width * 0.5f + 0.05f, 0.44f, 0.06f))
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var crank = PrimitiveFactory.Empty(root, CrankName, new Vector3(Width * 0.5f + 0.12f, 0.44f, 0.06f)).transform;
            crank.localRotation = Quaternion.Euler(35f, 0f, 0f);
            PrimitiveFactory.Cube(crank, "Arm", new Vector3(0.05f, 0.42f, 0.08f), brass, new Vector3(0f, 0.19f, 0f));
            PrimitiveFactory.Cylinder(crank, "Grip", 0.13f, 0.2f, MaterialLibrary.Lit(ArtPalette.Bone, 0.3f), new Vector3(0.1f, 0.38f, 0f))
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            return root.gameObject;
        }

        private static void Roller(Transform root, float offset)
        {
            var axis = PrimitiveFactory.Empty(root, RollerName, new Vector3(0f, Height + 0.01f, Feed.z + offset)).transform;
            var steel = MaterialLibrary.Lit(ArtPalette.BoneDim, 0.6f);
            PrimitiveFactory.Cylinder(axis, "Shaft", 0.09f, 1.2f, steel).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            for (var i = 0; i < 11; i++)
            {
                // 톱니: 얇은 정육면체를 번갈아 돌려 돌 때 이가 보이게 한다.
                var tooth = PrimitiveFactory.Cube(axis, "Tooth", new Vector3(0.045f, 0.13f, 0.13f), steel, new Vector3((i - 5) * 0.11f, 0f, 0f));
                tooth.transform.localRotation = Quaternion.Euler(offset < 0f ? i * 22f : i * 22f + 45f, 0f, 0f);
            }
        }

        // 옆면 단면(z, y)을 X로 밀어 만든 몸통. 앞(-Z) 윗부분이 경사다.
        private static void Body(ModelMesh m)
        {
            var p = new[]
            {
                new Vector2(-0.5f, 0.06f), new Vector2(-0.5f, 0.16f), new Vector2(-0.2f, Height),
                new Vector2(0.46f, Height), new Vector2(0.5f, 0.06f)
            };
            const float x = Width * 0.5f;
            Vector3 L(int i) => new Vector3(-x, p[i].y, p[i].x);
            Vector3 R(int i) => new Vector3(x, p[i].y, p[i].x);
            for (var i = 0; i < p.Length; i++)
            {
                var j = (i + 1) % p.Length;
                m.Quad(L(i), L(j), R(j), R(i));
            }

            for (var i = 1; i < p.Length - 1; i++)
            {
                m.Triangle(L(0), L(i + 1), L(i));
                m.Triangle(R(0), R(i), R(i + 1));
            }
        }
    }
}
