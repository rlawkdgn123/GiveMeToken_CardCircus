using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>기본 생성기보다 먼저 등록한다. 카탈로그의 실제 그림과 먼저 등록된 생성기는 유지한다.</summary>
    public static class ProceduralModels
    {
        public static void RegisterAll()
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TablePassObject, Bell);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.ShopRerollLever, Lever);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.ShopCanopy, Canopy);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableRail, Rail);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableCloth, Cloth);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.EnemyBase, Stand);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableDeckDraw, slot => Pile(slot, ArtPalette.Stripe));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableDeckDiscard, slot => Pile(slot, ArtPalette.BoneDim));
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.DiceBody, Die);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.UiIconWarning, Warning);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.TableRerollStack, Counter);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.BackdropFlag, Flag);
        }

        private static Material Brass => MaterialLibrary.Lit(ArtPalette.Mustard, 0.46f);

        private static GameObject Cloth(ArtSlot slot)
        {
            var felt = ProceduralTextures.Radial(ArtPalette.Felt, ArtPalette.FeltDeep, 512, 1.4f, grain: 0.11f);
            return PrimitiveFactory.Quad(slot.transform, "Cloth", Vector2.one,
                MaterialLibrary.Lit(ArtPalette.TextureTint, 0.08f, felt), facingUp: true);
        }

        private static GameObject Flag(ArtSlot slot)
        {
            var flag = Triangle(slot.transform, ArtPalette.Darken(ArtPalette.Stripe, 0.4f));
            flag.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            return flag;
        }

        private static GameObject Counter(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Counter");
            var frame = ModelMesh.Part(root.transform, "CounterFrame", Brass, m => m.Panel(0.12f, 0.12f));
            var window = ModelMesh.Part(frame.transform, "CounterWindow", MaterialLibrary.Unlit(ArtPalette.Ink),
                m => m.Panel(0.1f, 0f));
            window.transform.localScale = new Vector3(0.87f, 0.77f, 1f);
            window.transform.localPosition = Vector3.back * 0.003f;
            foreach (var side in new[] { -1, 1 })
            {
                var pin = ModelMesh.Part(root.transform, "CounterPin", MaterialLibrary.Unlit(ArtPalette.Mustard),
                    m => m.Turn(10, (0, 0), (0.023f, 0), (0.023f, 0.01f), (0, 0.01f)));
                pin.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                pin.transform.localPosition = new Vector3(side * 0.46f, 0f, -0.014f);
            }
            return root;
        }

        private static GameObject Bell(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "PassBell");
            ModelMesh.Part(root.transform, "BellFoot", MaterialLibrary.Lit(ArtPalette.Rail),
                m => m.Turn(32, (0, 0), (0.47f, 0), (0.5f, 0.04f), (0.48f, 0.09f), (0.4f, 0.12f), (0, 0.12f)));
            ModelMesh.Part(root.transform, "BellLip", MaterialLibrary.Unlit(ArtPalette.Mustard),
                m => m.Turn(32, (0.47f, 0.065f), (0.5f, 0.075f), (0.47f, 0.09f)));
            ModelMesh.Part(root.transform, "BellDome", Brass, m => m.Turn(36,
                (0, 0.12f), (0.39f, 0.12f), (0.445f, 0.15f), (0.44f, 0.18f), (0.4f, 0.20f),
                (0.38f, 0.29f), (0.345f, 0.355f), (0.29f, 0.415f), (0.215f, 0.46f),
                (0.13f, 0.485f), (0.09f, 0.49f), (0.08f, 0.52f), (0, 0.52f)));
            ModelMesh.Part(root.transform, "Plunger", Brass, m => m.Turn(24,
                (0, 0.48f), (0.036f, 0.48f), (0.036f, 0.60f), (0.115f, 0.62f),
                (0.12f, 0.65f), (0.095f, 0.675f), (0, 0.69f)));
            return root;
        }

        private static GameObject Lever(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "RerollLever");
            ModelMesh.Part(root.transform, "LeverFoot", Brass, m => m.Turn(16,
                (0, -0.5f), (0.24f, -0.5f), (0.26f, -0.47f), (0.23f, -0.43f),
                (0.15f, -0.41f), (0.09f, -0.31f), (0, -0.31f)));
            var arm = PrimitiveFactory.Empty(root.transform, "Arm", new Vector3(0f, -0.38f, 0f));
            ModelMesh.Part(arm.transform, "LeverShaft", Brass, m => m.Turn(12,
                (0, 0), (0.06f, 0), (0.045f, 0.15f), (0.028f, 0.60f),
                (0.065f, 0.63f), (0.065f, 0.67f), (0, 0.67f)));
            ModelMesh.Part(arm.transform, "LeverGrip", MaterialLibrary.Lit(ArtPalette.Stripe),
                m => m.Turn(16, (0, 0.63f), (0.075f, 0.65f), (0.114f, 0.69f), (0.125f, 0.75f),
                    (0.114f, 0.81f), (0.075f, 0.85f), (0, 0.875f)));
            return root;
        }

        private static GameObject Stand(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "StandBase");
            ModelMesh.Part(root.transform, "Plinth", MaterialLibrary.Lit(ArtPalette.Rail),
                m => m.Turn(24, (0, -0.5f), (0.46f, -0.5f), (0.5f, -0.25f),
                    (0.48f, 0.15f), (0.41f, 0.5f), (0, 0.5f)));
            ModelMesh.Part(root.transform, "PlinthTrim", Brass,
                m => m.Turn(24, (0.49f, -0.2f), (0.502f, -0.12f), (0.49f, 0.02f)));
            foreach (var side in new[] { -1, 1 })
            {
                var jaw = ModelMesh.Part(root.transform, "StandJaw", MaterialLibrary.Lit(ArtPalette.Rail),
                    m => m.Panel(0.12f, 1f));
                jaw.transform.localScale = new Vector3(0.66f, 0.38f, 0.06f);
                jaw.transform.localPosition = new Vector3(0f, 0.62f, side * 0.055f - 0.03f);
            }
            return root;
        }

        private static GameObject Pile(ArtSlot slot, Color32 cover)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Pile");
            for (var i = 0; i < 6; i++)
            {
                var color = i == 5 ? cover : i % 2 == 0 ? ArtPalette.Rail : ArtPalette.BoneDim;
                var layer = ModelMesh.Part(root.transform, "StackLayer", MaterialLibrary.Lit(color),
                    m => m.Panel(0.04f, 1f));
                layer.transform.localScale = new Vector3(1f, 1f, 1f / 6f);
                layer.transform.localRotation = Quaternion.Euler(90f, (i % 3 - 1) * 0.8f, 0f);
                layer.transform.localPosition = Vector3.up * ((i + 1) / 6f);
            }
            return root;
        }

        private static GameObject Die(ArtSlot slot) =>
            ModelMesh.Part(slot.transform, "RoundedDie", MaterialLibrary.Lit(ArtPalette.BoneDim), m =>
            {
                // 각 면의 가장자리만 세분하고 안쪽 정육면체에서 반경 0.07만큼 밀어낸다.
                var cuts = new[] { -0.5f, -0.465f, -0.43f, 0.43f, 0.465f, 0.5f };
                foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    var u = normal.y == 0f ? Vector3.up : Vector3.right;
                    var v = Vector3.Cross(normal, u);
                    Vector3 Point(int x, int y)
                    {
                        var p = normal * 0.5f + u * cuts[x] + v * cuts[y];
                        var core = Vector3.Max(-Vector3.one * 0.43f, Vector3.Min(Vector3.one * 0.43f, p));
                        return core + (p - core).normalized * 0.07f;
                    }
                    for (var x = 0; x < cuts.Length - 1; x++)
                    for (var y = 0; y < cuts.Length - 1; y++)
                        m.Quad(Point(x, y), Point(x + 1, y), Point(x + 1, y + 1), Point(x, y + 1));
                }
            });

        // 가로·세로 레일이 같은 메시를 쓰도록 높이별 사각 고리를 잇는다.
        private static GameObject Rail(ArtSlot slot) =>
            ModelMesh.Part(slot.transform, "MouldedRail", MaterialLibrary.Lit(ArtPalette.Rail, 0.28f), m =>
            {
                var rings = new[] { new Vector2(0.47f, -0.5f), new Vector2(0.5f, -0.36f),
                    new Vector2(0.5f, 0.14f), new Vector2(0.484f, 0.2f), new Vector2(0.5f, 0.26f),
                    new Vector2(0.492f, 0.4f), new Vector2(0.47f, 0.5f) };
                Vector3 Corner(int i, int j)
                {
                    var r = rings[j];
                    return new Vector3((i == 0 || i == 3 ? 1 : -1) * r.x, r.y, (i < 2 ? 1 : -1) * r.x);
                }
                for (var i = 0; i < 4; i++)
                {
                    var next = (i + 1) % 4;
                    for (var j = 1; j < rings.Length; j++)
                        m.Quad(Corner(i, j - 1), Corner(i, j), Corner(next, j), Corner(next, j - 1));
                    m.Triangle(Vector3.up * 0.5f, Corner(next, rings.Length - 1), Corner(i, rings.Length - 1));
                    m.Triangle(Vector3.down * 0.5f, Corner(i, 0), Corner(next, 0));
                }
            });

        private static GameObject Canopy(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "Canopy");
            for (var band = 0; band < 24; band++)
            {
                var cloth = MaterialLibrary.Lit(band % 2 == 0 ? ArtPalette.Stripe : ArtPalette.Bone, 0.1f);
                var piece = ModelMesh.Part(root.transform, "ScallopedBand", cloth, m =>
                {
                    // 지붕의 -Z가 겉면이다. 앞단에서 천을 아래(+Z)로 접고 둥근 끝단을 만든다.
                    Vector3 P(int x, int row)
                    {
                        var t = x / 8f;
                        var arch = Mathf.Sin(t * Mathf.PI);
                        var z = -0.025f * arch;
                        if (row == 0) return new Vector3(t - 0.5f, 0.5f, z);
                        if (row == 1) return new Vector3(t - 0.5f, -0.4f, z - 0.035f);
                        return new Vector3(t - 0.5f, -0.45f, 0.09f + arch * 0.13f);
                    }
                    for (var x = 0; x < 8; x++)
                    for (var row = 0; row < 2; row++)
                    {
                        var a = P(x, row);
                        var b = P(x + 1, row);
                        var c = P(x + 1, row + 1);
                        var d = P(x, row + 1);
                        var offset = new Vector3(0f, 0.012f, 0.025f);
                        m.Quad(a, b, c, d);
                        m.Quad(d + offset, c + offset, b + offset, a + offset);
                        if (x == 0) m.Quad(a, d, d + offset, a + offset);
                        if (x == 7) m.Quad(c, b, b + offset, c + offset);
                        if (row == 0) m.Quad(b, a, a + offset, b + offset);
                        if (row == 1) m.Quad(d, c, c + offset, d + offset);
                    }
                });
                piece.transform.localScale = new Vector3(1f / 24f, 1f, 1f);
                piece.transform.localPosition = Vector3.right * ((band + 0.5f) / 24f - 0.5f);
            }
            return root;
        }

        private static GameObject Warning(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "WarningIcon");
            Triangle(root.transform, ArtPalette.Ink);
            var fill = Triangle(root.transform, ArtPalette.Blood);
            fill.transform.localScale = new Vector3(0.82f, 0.82f, 1f);
            fill.transform.localPosition = new Vector3(0f, -0.025f, -0.002f);
            return root;
        }

        internal static GameObject Triangle(Transform parent, Color32 color) =>
            ModelMesh.Part(parent, "Triangle", MaterialLibrary.Unlit(color), m =>
                m.Triangle(new Vector3(-0.5f, -0.5f), new Vector3(0f, 0.5f), new Vector3(0.5f, -0.5f)));
    }
}
