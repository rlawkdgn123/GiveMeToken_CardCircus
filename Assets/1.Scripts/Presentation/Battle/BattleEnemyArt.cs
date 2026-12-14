using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 슬롯의 코드 생성 임시 아트(ART_BIBLE §6.4, §8.4). 스탠디는 발밑이 원점이고 높이 1, 너비 0.75인 단위 도형이며
    /// 슬롯 scale = (H, H, 1)로 크기를 정한다(비율이 그대로 유지됨). 등급별 장식(뿔, 왕관, 외곽선 색)은 EnemyStandeeView가 슬롯 밖에서 얹는다.
    /// </summary>
    public static class BattleEnemyArt
    {
        public static void RegisterAll()
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyStandee, BuildStandee);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyBase, BuildBase);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyShadow, BuildShadow);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyNameTag, BuildNameTag);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyInfoBoard, BuildInfoBoard);
        }

        /// <summary>실루엣: Soot 몸통 + 뼈색 머리 원 + 먹색 눈 + 웃는 입(서커스풍 불길한 인상).</summary>
        private static GameObject BuildStandee(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Standee");
            var bodyMaterial = MaterialLibrary.Lit(ArtPalette.Soot, 0.1f);
            var skin = MaterialLibrary.Lit(ArtPalette.BoneDim, 0.1f);
            var ink = MaterialLibrary.Unlit(ArtPalette.Ink);
            var grin = MaterialLibrary.Unlit(ArtPalette.Bone);

            // 몸통(어깨가 넓은 사각) + 가슴 장식 줄무늬 한 줄(Stripe)
            PrimitiveFactory.Quad(root.transform, "Body", new Vector2(0.62f, 0.58f), bodyMaterial, new Vector3(0f, 0.29f, 0f));
            PrimitiveFactory.Quad(root.transform, "Sash", new Vector2(0.62f, 0.07f),
                MaterialLibrary.Unlit(ArtPalette.Darken(ArtPalette.Stripe, 0.2f)), new Vector3(0f, 0.36f, -0.002f));
            PrimitiveFactory.Quad(root.transform, "Neck", new Vector2(0.14f, 0.1f), bodyMaterial, new Vector3(0f, 0.62f, 0f));

            // 머리 원판(카메라를 향해 세워 둠)
            var head = PrimitiveFactory.Cylinder(root.transform, "Head", 0.34f, 0.01f, skin, new Vector3(0f, 0.78f, -0.003f));
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            PrimitiveFactory.Quad(root.transform, "EyeL", new Vector2(0.05f, 0.05f), ink, new Vector3(-0.07f, 0.82f, -0.012f));
            PrimitiveFactory.Quad(root.transform, "EyeR", new Vector2(0.05f, 0.05f), ink, new Vector3(0.07f, 0.82f, -0.012f));
            // 웃는 입: 가운데 가로 선 + 양 끝을 올린 작은 사각
            PrimitiveFactory.Quad(root.transform, "GrinMid", new Vector2(0.15f, 0.018f), grin, new Vector3(0f, 0.725f, -0.012f));
            PrimitiveFactory.Quad(root.transform, "GrinL", new Vector2(0.018f, 0.04f), grin, new Vector3(-0.075f, 0.74f, -0.012f));
            PrimitiveFactory.Quad(root.transform, "GrinR", new Vector2(0.018f, 0.04f), grin, new Vector3(0.075f, 0.74f, -0.012f));
            return root;
        }

        /// <summary>받침: Rail 원판. 슬롯 scale = (지름, 1, 지름).</summary>
        private static GameObject BuildBase(ArtSlot slot) =>
            PrimitiveFactory.Cylinder(slot.transform, "Base", 1f, 0.08f, MaterialLibrary.Lit(ArtPalette.Rail, 0.25f));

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
