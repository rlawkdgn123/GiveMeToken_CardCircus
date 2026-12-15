using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 카드·더미 슬롯의 코드 생성 임시 아트(ART_BIBLE §6.2). 생성물은 1 단위 기준이고 크기는 슬롯 scale이 정한다.
    /// 카드 앞면은 -Z 방향을 본다(카드 루트가 카메라를 향하게 회전된다). 상점 팀원도 이 슬롯 키를 그대로 쓴다.
    /// </summary>
    public static class BattleCardArt
    {
        public static void RegisterAll()
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardFaceBattle, BuildFace);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardBackBattle, BuildBack);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardArt, BuildArt);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardCost, BuildCostDisc);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardBasePlusMark, slot =>
                ModelMesh.Part(slot.transform, "BonusSeal", MaterialLibrary.Unlit(ArtPalette.Candle), m => m.Panel(0.32f, 0f)));
            ProceduralModels.RegisterAll();
        }

        /// <summary>앞면: Bone 위→아래 그라디언트 + 안쪽 Mustard 가는 선. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildFace(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Face");
            var gradient = ProceduralTextures.VerticalGradient(ArtPalette.Bone, ArtPalette.BoneDim);
            ModelMesh.Part(root.transform, "CardInk", MaterialLibrary.Unlit(ArtPalette.Ink), m => m.Panel(0.04f, 0f));
            var paper = ModelMesh.Part(root.transform, "CardPaper", MaterialLibrary.Unlit(ArtPalette.TextureTint, gradient),
                m => m.Panel(0.04f, 0f));
            paper.transform.localScale = new Vector3(0.98f, 0.986f, 1f);
            paper.transform.localPosition = Vector3.back * 0.0005f;

            var line = MaterialLibrary.Unlit(ArtPalette.Mustard);
            const float inset = 0.46f;
            const float w = 0.012f;
            PrimitiveFactory.Quad(root.transform, "Top", new Vector2(inset * 2f, w), line, new Vector3(0f, inset, -0.001f));
            PrimitiveFactory.Quad(root.transform, "Bottom", new Vector2(inset * 2f, w), line, new Vector3(0f, -inset, -0.001f));
            PrimitiveFactory.Quad(root.transform, "Left", new Vector2(w, inset * 2f), line, new Vector3(-inset, 0f, -0.001f));
            PrimitiveFactory.Quad(root.transform, "Right", new Vector2(w, inset * 2f), line, new Vector3(inset, 0f, -0.001f));
            return root;
        }

        /// <summary>뒷면: Stripe 바탕 + Mustard 원형 문장. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildBack(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Back");
            ModelMesh.Part(root.transform, "CardPaper", MaterialLibrary.Lit(ArtPalette.Stripe, 0.1f), m => m.Panel(0.04f, 0f));
            var emblem = PrimitiveFactory.Cylinder(root.transform, "Emblem", 0.45f, 0.004f, MaterialLibrary.Unlit(ArtPalette.Mustard),
                new Vector3(0f, 0f, -0.002f));
            emblem.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var inner = PrimitiveFactory.Cylinder(root.transform, "EmblemInner", 0.3f, 0.004f, MaterialLibrary.Unlit(ArtPalette.Stripe),
                new Vector3(0f, 0f, -0.004f));
            inner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return root;
        }

        /// <summary>그림 영역 임시 표현: FeltDeep 바탕. 도형은 카드 정의에 따라 선택. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildArt(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Art");
            PrimitiveFactory.Quad(root.transform, "Field", Vector2.one, MaterialLibrary.Unlit(ArtPalette.FeltDeep));
            return root;
        }

        /// <summary>비용 원: Mustard 원판. 슬롯 scale = 지름(숫자는 슬롯 밖 별도 텍스트).</summary>
        private static GameObject BuildCostDisc(ArtSlot slot)
        {
            var disc = PrimitiveFactory.Cylinder(slot.transform, "CostDisc", 1f, 0.02f, MaterialLibrary.Lit(ArtPalette.Mustard, 0.4f));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return disc;
        }

        internal static void AddSymbol(Transform parent, bool basic)
        {
            if (basic)
            {
                var die = ModelMesh.Part(parent, "CardDie", MaterialLibrary.Unlit(ArtPalette.Bone), m => m.Panel(0.14f, 0f));
                die.transform.localScale = new Vector3(0.47f, 0.47f, 1f);
                return;
            }
            var ring = ModelMesh.Part(parent, "EffectRing", MaterialLibrary.Unlit(ArtPalette.Mustard),
                m => m.Turn(24, (0.19f, 0f), (0.25f, 0f), (0.25f, 0.005f), (0.19f, 0.005f)));
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var arrow = ProceduralModels.Triangle(parent, ArtPalette.Bone);
            arrow.transform.localPosition = new Vector3(0.22f, 0.12f, -0.01f);
            arrow.transform.localScale = new Vector3(0.24f, 0.22f, 1f);
            arrow.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        }
    }
}
