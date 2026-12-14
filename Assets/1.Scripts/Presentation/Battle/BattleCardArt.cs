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
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableDeckDraw, slot => BuildPile(slot, ArtPalette.Stripe));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableDeckDiscard, slot => BuildPile(slot, ArtPalette.BoneDim));
        }

        /// <summary>앞면: Bone 위→아래 그라디언트 + 안쪽 Mustard 가는 선. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildFace(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Face");
            var gradient = ProceduralTextures.VerticalGradient(ArtPalette.Bone, ArtPalette.BoneDim);
            PrimitiveFactory.Quad(root.transform, "Base", Vector2.one, MaterialLibrary.Unlit(new Color32(255, 255, 255, 255), gradient));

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
            PrimitiveFactory.Quad(root.transform, "Base", Vector2.one, MaterialLibrary.Lit(ArtPalette.Stripe, 0.1f));
            var emblem = PrimitiveFactory.Cylinder(root.transform, "Emblem", 0.45f, 0.004f, MaterialLibrary.Unlit(ArtPalette.Mustard),
                new Vector3(0f, 0f, -0.002f));
            emblem.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var inner = PrimitiveFactory.Cylinder(root.transform, "EmblemInner", 0.3f, 0.004f, MaterialLibrary.Unlit(ArtPalette.Stripe),
                new Vector3(0f, 0f, -0.004f));
            inner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return root;
        }

        /// <summary>그림 영역 임시 표현: FeltDeep 사각 + 가운데 Bone 원. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildArt(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Art");
            PrimitiveFactory.Quad(root.transform, "Field", Vector2.one, MaterialLibrary.Unlit(ArtPalette.FeltDeep));
            var disc = PrimitiveFactory.Cylinder(root.transform, "Disc", 0.5f, 0.004f, MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Bone, 0.85f), null, true),
                new Vector3(0f, 0f, -0.002f));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return root;
        }

        /// <summary>비용 원: Mustard 원판. 슬롯 scale = 지름(숫자는 슬롯 밖 별도 텍스트).</summary>
        private static GameObject BuildCostDisc(ArtSlot slot)
        {
            var disc = PrimitiveFactory.Cylinder(slot.transform, "CostDisc", 1f, 0.02f, MaterialLibrary.Lit(ArtPalette.Mustard, 0.4f));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return disc;
        }

        /// <summary>카드 더미: 눕힌 직육면체. 슬롯 scale = (너비, 높이=쌓인 두께, 깊이).</summary>
        private static GameObject BuildPile(ArtSlot slot, Color32 color)
        {
            var material = MaterialLibrary.Lit(color, 0.15f);
            return PrimitiveFactory.Cube(slot.transform, "Pile", Vector3.one, material, new Vector3(0f, 0.5f, 0f));
        }
    }
}
