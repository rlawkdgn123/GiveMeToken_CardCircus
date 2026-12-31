using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>판의 앞면은 z=0, 몸체는 +Z 쪽이다. 글자와 입력 영역은 호출자가 별도로 둔다.</summary>
    public static class PanelModels
    {
        /// <summary>
        /// 카메라 앞에 띄우는 정보판·확인판을 테이블 조명에서 떼어 낸다. 스포트라이트 가까이 떠 있어 테두리가 하얗게 타고
        /// 테이블에 큰 그림자를 드리우던 문제를 막는다. 실제 그림(카탈로그)의 재질은 건드리지 않는다.
        /// </summary>
        public static void AsScreenPanel(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var material = renderer.sharedMaterial;
                if (material == null || material.hideFlags != HideFlags.HideAndDontSave ||
                    !material.shader.name.EndsWith("/Lit", System.StringComparison.Ordinal)) continue;
                renderer.sharedMaterial = MaterialLibrary.Unlit(ArtPalette.Darken(material.GetColor("_BaseColor"), 0.15f));
            }
        }

        internal static void RegisterAll()
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableHealthMeter, slot =>
                Board(slot, "HealthMeter", ArtPalette.Soot, 0.16f));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyInfoBoard, slot =>
                Board(slot, "InfoBoard", ArtPalette.Rail, 0.18f));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyNameTag, slot =>
                Board(slot, "NameTag", ArtPalette.Bone, 0.07f));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.UiPanel, Sign);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.UiButton, slot =>
                Board(slot, "Button", ArtPalette.Stripe, 0.12f));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.UiWarningConfirm, Sign);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyPhaseBanner, Sign);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyPhaseMark, slot =>
                Board(slot, "PhaseMark", ArtPalette.Blood, 0.06f));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableGoalBoard, Sign);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.ShopRowSign, Sign);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.ShopExitSign, ArrowSign);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.ShopItemCard, slot =>
                Board(slot, "ItemCard", ArtPalette.Bone, 0.065f));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.ShopGradeMark, slot =>
                Board(slot, "GradeMark", ArtPalette.Bone, 0.022f));
        }

        /// <summary>오른쪽을 가리키는 화살표 판자. 슬롯 scale = (너비, 높이, 1), 앞면 z=0.</summary>
        private static GameObject ArrowSign(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "ArrowSign");
            ModelMesh.Part(root.transform, "ArrowRim", MaterialLibrary.Lit(ArtPalette.Mustard, 0.45f), m => Arrow(m, 0f, 0f, 0.1f));
            ModelMesh.Part(root.transform, "ArrowFace", MaterialLibrary.Unlit(ArtPalette.Rail), m => Arrow(m, 0.028f, -0.012f, 0.02f));
            return root;
        }

        private static void Arrow(ModelMesh m, float inset, float front, float depth)
        {
            var y = 0.44f - inset * 2.4f;
            var tip = 0.5f - inset * 1.6f;
            var p = new[]
            {
                new Vector3(-0.5f + inset, -y, front), new Vector3(0.24f, -y, front), new Vector3(tip, 0f, front),
                new Vector3(0.24f, y, front), new Vector3(-0.5f + inset, y, front)
            };
            var back = Vector3.forward * depth;
            for (var i = 0; i < p.Length; i++)
            {
                var a = p[i];
                var b = p[(i + 1) % p.Length];
                m.Triangle(new Vector3(0f, 0f, front), b, a);
                m.Quad(a, b, b + back, a + back);
            }
        }

        private static GameObject Sign(ArtSlot slot) => Board(slot, "Sign", ArtPalette.Rail, 0.10f);

        private static GameObject Board(ArtSlot slot, string name, Color32 color, float depth) =>
            Create(slot.transform, name, Vector2.one, Vector3.zero, color, depth);

        // 슬롯 크기를 정한 뒤 호출한다. 간판의 기울기와 무관하게 받침 바닥은 테이블(y=0)에 놓는다.
        public static void AddTableStand(ArtSlot slot)
        {
            if (slot.FillKind != ArtFillKind.Placeholder) return;
            var mount = slot.transform.TransformPoint(new Vector3(0f, -0.32f, 0.12f));
            if (mount.y <= 0.08f) return;
            var stand = PrimitiveFactory.Empty(slot.transform.parent, "SignStand").transform;
            stand.SetPositionAndRotation(new Vector3(mount.x, 0f, mount.z), Quaternion.identity);
            var foot = ModelMesh.Part(stand, "SignFoot", MaterialLibrary.Lit(ArtPalette.Rail),
                m => m.Turn(24, (0f, 0f), (0.48f, 0f), (0.5f, 0.04f), (0.44f, 0.09f), (0f, 0.09f)));
            foot.transform.localScale = new Vector3(slot.transform.localScale.x * 0.66f, 1f, 0.62f);
            var post = ModelMesh.Part(stand, "SignPost", MaterialLibrary.Lit(ArtPalette.Mustard, 0.4f),
                m => m.Turn(12, (0f, 0f), (0.13f, 0f), (0.13f, 0.12f), (0.07f, 0.17f),
                    (0.07f, 0.88f), (0.11f, 0.9f), (0.11f, 1f), (0f, 1f)));
            post.transform.localScale = new Vector3(1f, mount.y, 1f);
        }

        public static GameObject Create(Transform parent, string name, Vector2 size, Vector3 localPosition,
            Color32 fill, float depth = 0.08f)
        {
            var root = PrimitiveFactory.Empty(parent, name, localPosition);
            var t = root.transform;
            t.localScale = new Vector3(size.x, size.y, depth);
            var wood = ModelMesh.Part(t, "PlaqueCarcass", MaterialLibrary.Lit(ArtPalette.Rail), Carcass);
            wood.transform.localPosition = Vector3.forward * 0.1f;
            var trim = ModelMesh.Part(t, "PlaqueTrim", MaterialLibrary.Lit(ArtPalette.Mustard, 0.45f),
                m => m.Panel(0.072f, 1f));
            trim.transform.localScale = new Vector3(0.955f, 0.94f, 0.09f);
            trim.transform.localPosition = Vector3.forward * 0.04f;
            var face = ModelMesh.Part(t, "PlaqueInset", MaterialLibrary.Unlit(fill),
                m => m.Panel(0.055f, 1f));
            // ShopScreen은 GradeMark/Fill 렌더러에 등급 재질을 적용한다.
            face.name = "Fill";
            face.transform.localScale = new Vector3(0.92f, 0.88f, 0.06f);
            return root;
        }

        // 모서리를 자른 팔각 단면에 앞 경사, 옆면, 뒤 경사를 이어 닫는다.
        private static void Carcass(ModelMesh m)
        {
            var corners = new[]
            {
                new Vector2(-0.43f, -0.5f), new Vector2(0.43f, -0.5f),
                new Vector2(0.5f, -0.43f), new Vector2(0.5f, 0.43f),
                new Vector2(0.43f, 0.5f), new Vector2(-0.43f, 0.5f),
                new Vector2(-0.5f, 0.43f), new Vector2(-0.5f, -0.43f)
            };
            Vector3 Point(int i, float scale, float z) =>
                new Vector3(corners[i].x * scale, corners[i].y * scale, z);
            for (var i = 0; i < corners.Length; i++)
            {
                var j = (i + 1) % corners.Length;
                var a = Point(i, 0.96f, 0f);
                var b = Point(j, 0.96f, 0f);
                var c = Point(i, 1f, 0.18f);
                var d = Point(j, 1f, 0.18f);
                var e = Point(i, 1f, 0.80f);
                var f = Point(j, 1f, 0.80f);
                var g = Point(i, 0.97f, 0.90f);
                var h = Point(j, 0.97f, 0.90f);
                m.Triangle(Vector3.zero, b, a);
                m.Quad(a, b, d, c);
                m.Quad(c, d, f, e);
                m.Quad(e, f, h, g);
                m.Triangle(Vector3.forward * 0.90f, g, h);
            }
        }
    }
}
