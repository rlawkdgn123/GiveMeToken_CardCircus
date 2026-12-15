using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 전투 테이블·배경 슬롯의 코드 생성 임시 아트(ART_BIBLE §6.1). 슬롯 키마다 생성기를 한 곳에 모은다.
    /// 생성물은 모두 1 단위 기준이고, 실제 크기는 슬롯 부모의 localScale이 정한다(BattleLayout 주석).
    /// </summary>
    public static class BattleTableArt
    {
        public static void RegisterAll()
        {
            // 절차적 메시 모델(Art/Models)을 먼저 등록한다. 아래 기존 생성기는 IfAbsent라 같은 키는 건너뛴다(상점도 이 함수를 먼저 부른다).
            ProceduralModels.RegisterAll();
            RegisterOnce(ArtSlotKeys.TableCloth, BuildCloth);
            RegisterOnce(ArtSlotKeys.TableRail, BuildRail);
            RegisterOnce(ArtSlotKeys.TableCorner, BuildCorner);
            RegisterOnce(ArtSlotKeys.BackdropTent, BuildTent);
            RegisterOnce(ArtSlotKeys.BackdropFlag, BuildFlag);
            RegisterOnce(ArtSlotKeys.FrameVignette, BuildVignette);
            RegisterOnce(ArtSlotKeys.TableHealthMeter, BuildHealthMeter);
            RegisterOnce(ArtSlotKeys.TablePassObject, BuildPassBell);
        }

        private static void RegisterOnce(string key, System.Func<ArtSlot, GameObject> builder)
        {
            ArtResolver.RegisterPlaceholderIfAbsent(key, builder);
        }

        /// <summary>Felt 방사 그라디언트(가운데 밝고 가장자리 FeltDeep). 슬롯 scale = (너비, 1, 깊이).</summary>
        private static GameObject BuildCloth(ArtSlot slot)
        {
            var texture = ProceduralTextures.Radial(ArtPalette.Felt, ArtPalette.FeltDeep, 256, 1.4f);
            var material = MaterialLibrary.Lit(new Color32(255, 255, 255, 255), 0.08f, texture);
            return PrimitiveFactory.Quad(slot.transform, "Cloth", Vector2.one, material, facingUp: true);
        }

        /// <summary>레일 한 변. 슬롯 scale = (길이, 높이, 두께).</summary>
        private static GameObject BuildRail(ArtSlot slot)
        {
            var material = MaterialLibrary.Lit(ArtPalette.Rail, 0.25f);
            return PrimitiveFactory.Cube(slot.transform, "Rail", Vector3.one, material);
        }

        /// <summary>모서리 장식: Mustard 전구 구체. 슬롯 scale = 지름.</summary>
        private static GameObject BuildCorner(ArtSlot slot)
        {
            var material = MaterialLibrary.Lit(ArtPalette.Mustard, 0.5f);
            return PrimitiveFactory.Sphere(slot.transform, "Bulb", 1f, material);
        }

        /// <summary>천막 뒷벽: 위 Soot → 아래 Void 그라디언트 + 위쪽 줄무늬 띠. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildTent(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Tent");
            var gradient = ProceduralTextures.VerticalGradient(ArtPalette.Soot, ArtPalette.Void);
            PrimitiveFactory.Quad(root.transform, "Wall", Vector2.one, MaterialLibrary.Unlit(new Color32(255, 255, 255, 255), gradient));

            const int bands = 16;
            var stripe = ArtPalette.Darken(ArtPalette.Stripe, 0.55f);
            var bone = ArtPalette.Darken(ArtPalette.Bone, 0.75f);
            for (var i = 0; i < bands; i++)
            {
                var x = (i + 0.5f) / bands - 0.5f;
                var color = (i % 2 == 0) ? stripe : bone;
                PrimitiveFactory.Quad(root.transform, $"Band{i}", new Vector2(1f / bands, 0.22f),
                    MaterialLibrary.Unlit(color), new Vector3(x, 0.39f, -0.01f));
            }

            return root;
        }

        /// <summary>배경 장식 깃발: Stripe 세로 판. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildFlag(ArtSlot slot)
        {
            var material = MaterialLibrary.Unlit(ArtPalette.Darken(ArtPalette.Stripe, 0.4f));
            return PrimitiveFactory.Quad(slot.transform, "Flag", Vector2.one, material);
        }

        /// <summary>내 체력 간판(§6.11, §8 Table.HealthMeter): Rail 판 + Mustard 테두리. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildHealthMeter(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "HealthMeter");
            PrimitiveFactory.Quad(root.transform, "Frame", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Mustard));
            PrimitiveFactory.Quad(root.transform, "Plate", new Vector2(0.95f, 0.92f), MaterialLibrary.Unlit(ArtPalette.Soot),
                new Vector3(0f, 0f, -0.002f));
            return root;
        }

        /// <summary>행동 패스 임시 사물(§6.5): 놋쇠 서비스 벨. 받침 원통 + 반구 + 누름 꼭지. 슬롯 scale = 지름(1 단위 기준).</summary>
        private static GameObject BuildPassBell(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "PassBell");
            var brass = MaterialLibrary.Lit(ArtPalette.Mustard, 0.55f);
            PrimitiveFactory.Cylinder(root.transform, "Base", 1f, 0.12f, MaterialLibrary.Lit(ArtPalette.Rail, 0.3f), new Vector3(0f, 0.06f, 0f));
            PrimitiveFactory.Sphere(root.transform, "Dome", 0.8f, brass, new Vector3(0f, 0.14f, 0f));
            PrimitiveFactory.Cylinder(root.transform, "Stem", 0.08f, 0.16f, brass, new Vector3(0f, 0.6f, 0f));
            PrimitiveFactory.Sphere(root.transform, "Knob", 0.16f, brass, new Vector3(0f, 0.7f, 0f));
            return root;
        }

        /// <summary>화면 비네트: 중앙 투명, 가장자리 Void. 카메라 앞에 붙이는 쿼드용. 슬롯 scale = 화면을 덮는 크기.</summary>
        private static GameObject BuildVignette(ArtSlot slot)
        {
            var texture = ProceduralTextures.Vignette(new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 150), 128, 0.7f);
            var material = MaterialLibrary.Unlit(new Color32(255, 255, 255, 255), texture, transparent: true);
            return PrimitiveFactory.Quad(slot.transform, "Vignette", Vector2.one, material);
        }
    }
}
