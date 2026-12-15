using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 슬롯의 코드 생성 임시 아트(ART_BIBLE §6.4, §8.4). 스탠디는 발밑이 원점이고 높이 1, 너비 1인 단위 도형이며
    /// 슬롯 scale = (W, H, 1)로 크기를 정한다(비율이 그대로 유지됨). 등급별 장식(뿔, 왕관, 외곽선 색)은 EnemyStandeeView가 슬롯 밖에서 얹는다.
    /// </summary>
    public static class BattleEnemyArt
    {
        public static void RegisterAll()
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyStandee, BuildStandee);
            ProceduralModels.RegisterAll();
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyShadow, BuildShadow);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyNameTag, BuildNameTag);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyInfoBoard, BuildInfoBoard);
        }

        /// <summary>실루엣: Soot 몸통 + 뼈색 머리 원 + 먹색 눈 + 웃는 입(서커스풍 불길한 인상).</summary>
        private static GameObject BuildStandee(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Standee");
            var bodyMaterial = MaterialLibrary.Unlit(ArtPalette.Soot);
            var skin = MaterialLibrary.Unlit(ArtPalette.BoneDim);
            var ink = MaterialLibrary.Unlit(ArtPalette.Ink);
            var grin = MaterialLibrary.Unlit(ArtPalette.Bone);

            var panel = ModelMesh.Part(root.transform, "StandeePanel", bodyMaterial, m => m.Panel(0.035f, 1f));
            panel.transform.localScale = new Vector3(1f, 1f, 0.03f);
            panel.transform.localPosition = new Vector3(0f, 0.5f, 0.005f);
            ModelMesh.Part(root.transform, "TrapezeCoat", MaterialLibrary.Unlit(ArtPalette.FeltDeep), m =>
                m.Quad(new Vector3(-0.31f, 0f, 0f), new Vector3(-0.42f, 0.56f, 0f),
                    new Vector3(0.42f, 0.56f, 0f), new Vector3(0.31f, 0f, 0f)));
            PrimitiveFactory.Quad(root.transform, "Sash", new Vector2(0.76f, 0.065f),
                MaterialLibrary.Unlit(ArtPalette.Stripe), new Vector3(0f, 0.36f, -0.002f));
            var head = PrimitiveFactory.Cylinder(root.transform, "Head", 0.34f, 0.01f, skin, new Vector3(0f, 0.755f, -0.003f));
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            head.transform.localScale = Vector3.Scale(head.transform.localScale, new Vector3(1.28f, 1f, 1f));
            foreach (var side in new[] { -1, 1 })
            {
                var eye = ProceduralModels.Triangle(root.transform, ArtPalette.Ink);
                eye.transform.localPosition = new Vector3(side * 0.09f, 0.8f, -0.012f);
                eye.transform.localScale = new Vector3(0.075f, 0.07f, 1f);
                eye.transform.localRotation = Quaternion.Euler(0f, 0f, side * -18f);
            }
            ModelMesh.Part(root.transform, "Grin", grin, m =>
            {
                Vector3 Lip(float x, float y) => new Vector3(x * 0.125f, 0.69f + 0.05f * x * x + y, -0.012f);
                for (var i = 0; i < 12; i++)
                {
                    var a = i / 6f - 1f;
                    var b = (i + 1) / 6f - 1f;
                    m.Quad(Lip(a, 0f), Lip(a, 0.02f), Lip(b, 0.02f), Lip(b, 0f));
                }
            });
            return root;
        }

        /// <summary>바닥 그림자: 어두운 반투명 타원판. 슬롯 scale = (너비, 1, 깊이).</summary>
        private static GameObject BuildShadow(ArtSlot slot) =>
            PrimitiveFactory.Cylinder(slot.transform, "Shadow", 1f, 0.005f,
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.55f), null, true));

        /// <summary>이름표 바탕: Bone 사각 + Ink 가는 테두리. 슬롯 scale = (너비, 높이, 1). 글자는 슬롯 밖 별도 텍스트.</summary>
        private static GameObject BuildNameTag(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "NameTag");
            PrimitiveFactory.Quad(root.transform, "Border", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Ink));
            PrimitiveFactory.Quad(root.transform, "Plate", new Vector2(0.96f, 0.82f), MaterialLibrary.Lit(ArtPalette.Bone, 0.1f),
                new Vector3(0f, 0f, -0.002f));
            return root;
        }

        /// <summary>정보 간판: Rail 사각 + Mustard 테두리. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildInfoBoard(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "InfoBoard");
            PrimitiveFactory.Quad(root.transform, "Border", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Mustard));
            PrimitiveFactory.Quad(root.transform, "Plate", new Vector2(0.97f, 0.95f), MaterialLibrary.Lit(ArtPalette.Rail, 0.2f),
                new Vector3(0f, 0f, -0.002f));
            return root;
        }
    }
}
