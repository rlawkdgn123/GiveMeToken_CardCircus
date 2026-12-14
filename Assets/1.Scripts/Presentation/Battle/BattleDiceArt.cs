using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 주사위 슬롯의 코드 생성 임시 아트(ART_BIBLE §6.3, §8.3). 생성물은 1 단위 기준이고 크기는 슬롯 scale이 정한다.
    /// 면 숫자는 슬롯 안에 굽지 않고 DieView가 별도 텍스트로 올린다.
    /// </summary>
    public static class BattleDiceArt
    {
        public static void RegisterAll()
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.DiceBody, BuildBody);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.DiceFace, BuildFace);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.DiceWell, BuildWell);
        }

        /// <summary>몸통: Bone 큐브(뼈 주사위 톤). 슬롯 scale = 한 변.</summary>
        private static GameObject BuildBody(ArtSlot slot) =>
            PrimitiveFactory.Cube(slot.transform, "Body", Vector3.one, MaterialLibrary.Lit(ArtPalette.BoneDim, 0.2f));

        /// <summary>면 판: Bone 사각 한 장(숫자 바탕). 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildFace(ArtSlot slot) =>
            PrimitiveFactory.Quad(slot.transform, "Face", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Bone));

        /// <summary>주사위 우물: 테이블에 박힌 어두운 원판. 슬롯 scale = (지름, 1, 지름).</summary>
        private static GameObject BuildWell(ArtSlot slot) =>
            PrimitiveFactory.Cylinder(slot.transform, "Well", 1f, 0.02f, MaterialLibrary.Lit(ArtPalette.Void, 0.05f));
    }
}
