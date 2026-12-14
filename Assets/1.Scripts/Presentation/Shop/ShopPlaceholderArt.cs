using Game.Presentation.Art;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 슬롯의 코드 생성 임시 아트(ART_BIBLE §6.6, §8.5). 슬롯 키마다 생성기를 한 곳에 모은다.
    /// 생성물은 모두 1 단위 기준이고 실제 크기는 슬롯 부모의 localScale이 정한다(BattleTableArt와 같은 규칙).
    /// 글자·숫자는 슬롯 안에 굽지 않고 ShopScreen이 별도 텍스트로 올린다(ART_BIBLE §7-5).
    /// 색 변경이 필요한 면(등급 표식)은 이름이 "Fill"인 자식을 쓴다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ShopPlaceholderArt
    {
        public const string FillName = "Fill";
        public const string ArmName = "Arm";

        private static readonly Color32 White = new Color32(255, 255, 255, 255);

        public static void RegisterAll()
        {
            RegisterOnce(ArtSlotKeys.ShopCanopy, BuildCanopy);
            RegisterOnce(ArtSlotKeys.ShopShelf, BuildShelf);
            RegisterOnce(ArtSlotKeys.ShopItemCard, BuildItemCard);
            RegisterOnce(ArtSlotKeys.ShopRowSign, BuildSign);
            RegisterOnce(ArtSlotKeys.ShopPriceTag, BuildPriceTag);
            RegisterOnce(ArtSlotKeys.ShopGradeMark, BuildGradeMark);
            RegisterOnce(ArtSlotKeys.ShopRerollLever, BuildRerollLever);
            RegisterOnce(ArtSlotKeys.ShopExitSign, BuildSign);
            RegisterOnce(ArtSlotKeys.UiIconWarning, BuildWarningIcon);
            RegisterOnce(ArtSlotKeys.UiWarningConfirm, BuildSign);
        }

        /// <summary>경고 아이콘 바탕: Blood 삼각형 + Ink 외곽(§6.11). 느낌표는 글자로 화면이 올린다. 슬롯 scale = 균등.</summary>
        private static GameObject BuildWarningIcon(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "WarningIcon");
            Triangle(root.transform, "Outline", 1f, MaterialLibrary.Unlit(ArtPalette.Ink), 0f);
            Triangle(root.transform, FillName, 0.8f, MaterialLibrary.Unlit(ArtPalette.Blood), -0.005f);
            return root;
        }

        private static void Triangle(Transform parent, string name, float size, Material material, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -0.04f * size, z);
            var half = size * 0.5f;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-half, -half * 0.9f, 0f), new Vector3(0f, half * 1.0f, 0f), new Vector3(half, -half * 0.9f, 0f)
            };
            // 시계 방향 감기: 카메라(-Z 쪽)에서 앞면으로 보인다.
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void RegisterOnce(string key, System.Func<ArtSlot, GameObject> builder)
        {
            ArtResolver.RegisterPlaceholderIfAbsent(key, builder);
        }

        /// <summary>천막 지붕 띠: Stripe/Bone 번갈아 세로 줄무늬. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildCanopy(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Canopy");
            PrimitiveFactory.Quad(root.transform, "Back", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Soot));
            const int bands = 24;
            var stripe = MaterialLibrary.Unlit(ArtPalette.Darken(ArtPalette.Stripe, 0.1f));
            var bone = MaterialLibrary.Unlit(ArtPalette.Darken(ArtPalette.Bone, 0.25f));
            for (var i = 0; i < bands; i++)
            {
                var x = (i + 0.5f) / bands - 0.5f;
                PrimitiveFactory.Quad(root.transform, $"Band{i}", new Vector2(1f / bands, 0.82f),
                    i % 2 == 0 ? stripe : bone, new Vector3(x, 0.09f, -0.01f));
            }

            PrimitiveFactory.Quad(root.transform, "Hem", new Vector2(1f, 0.1f),
                MaterialLibrary.Unlit(ArtPalette.Mustard), new Vector3(0f, -0.45f, -0.02f));
            return root;
        }

        /// <summary>어두운 선반 한 줄. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildShelf(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Shelf");
            var gradient = ProceduralTextures.VerticalGradient(ArtPalette.Soot, ArtPalette.Void);
            PrimitiveFactory.Quad(root.transform, "Back", Vector2.one, MaterialLibrary.Unlit(White, gradient));
            PrimitiveFactory.Quad(root.transform, "Board", new Vector2(1f, 0.04f),
                MaterialLibrary.Unlit(ArtPalette.Rail), new Vector3(0f, -0.5f, -0.01f));
            PrimitiveFactory.Quad(root.transform, "Edge", new Vector2(1f, 0.012f),
                MaterialLibrary.Unlit(ArtPalette.Mustard), new Vector3(0f, -0.48f, -0.02f));
            return root;
        }

        /// <summary>간판 카드 프레임(5:7). Ink 외곽선 + Mustard 안쪽 선 + Bone 그라디언트. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildItemCard(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "ItemCard");
            PrimitiveFactory.Quad(root.transform, "Outline", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Ink));
            PrimitiveFactory.Quad(root.transform, "Frame", new Vector2(0.95f, 0.96f),
                MaterialLibrary.Unlit(ArtPalette.Mustard), new Vector3(0f, 0f, -0.005f));
            var gradient = ProceduralTextures.VerticalGradient(ArtPalette.Bone, ArtPalette.BoneDim);
            PrimitiveFactory.Quad(root.transform, FillName, new Vector2(0.92f, 0.93f),
                MaterialLibrary.Unlit(White, gradient), new Vector3(0f, 0f, -0.01f));
            return root;
        }

        /// <summary>줄 이름·나가기 간판 바탕. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildSign(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Sign");
            PrimitiveFactory.Quad(root.transform, "Frame", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Mustard));
            PrimitiveFactory.Quad(root.transform, FillName, new Vector2(0.94f, 0.88f),
                MaterialLibrary.Unlit(ArtPalette.Rail), new Vector3(0f, 0f, -0.005f));
            return root;
        }

        /// <summary>가격표: Mustard 원판 + Ink 테두리. 슬롯 scale = (지름, 지름, 1).</summary>
        private static GameObject BuildPriceTag(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "PriceTag");
            var rim = PrimitiveFactory.Cylinder(root.transform, "Rim", 1f, 0.02f,
                MaterialLibrary.Unlit(ArtPalette.Ink));
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var disc = PrimitiveFactory.Cylinder(root.transform, FillName, 0.88f, 0.02f,
                MaterialLibrary.Unlit(ArtPalette.Mustard), new Vector3(0f, 0f, -0.012f));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return root;
        }

        /// <summary>등급 표식 바탕 사각. 색은 화면이 Fill의 재질을 바꿔 정한다. 슬롯 scale = (너비, 높이, 1).</summary>
        private static GameObject BuildGradeMark(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "GradeMark");
            PrimitiveFactory.Quad(root.transform, "Outline", Vector2.one, MaterialLibrary.Unlit(ArtPalette.Ink));
            PrimitiveFactory.Quad(root.transform, FillName, new Vector2(0.86f, 0.82f),
                MaterialLibrary.Unlit(ArtPalette.Bone), new Vector3(0f, 0f, -0.005f));
            return root;
        }

        /// <summary>
        /// 리롤 레버: 원기둥 받침 + 막대 + 구체. 보드 평면 위에 선 높이 1 단위. 슬롯 scale은 균등.
        /// "Arm" 자식이 받침 위 회전 축이라 이것만 돌리면 당기는 연출이 된다.
        /// </summary>
        private static GameObject BuildRerollLever(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "RerollLever");
            var brass = MaterialLibrary.Unlit(ArtPalette.Mustard);
            var dark = MaterialLibrary.Unlit(ArtPalette.Darken(ArtPalette.Mustard, 0.45f));
            var plate = PrimitiveFactory.Cylinder(root.transform, "Base", 0.5f, 0.12f, dark, new Vector3(0f, -0.5f, 0f));
            plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var pivot = PrimitiveFactory.Empty(root.transform, ArmName, new Vector3(0f, -0.42f, -0.06f));
            PrimitiveFactory.Cylinder(pivot.transform, "Rod", 0.07f, 0.8f, brass, new Vector3(0f, 0.4f, 0f));
            PrimitiveFactory.Sphere(pivot.transform, "Knob", 0.22f, MaterialLibrary.Unlit(ArtPalette.Stripe),
                new Vector3(0f, 0.84f, 0f));
            return root;
        }
    }
}
