using System.Collections;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Progression
{
    public enum NodeCardFace { GeneralBattle, Event, Elite, Boss }

    // 카드와 팩의 공통 인쇄 무늬. 슬롯 안은 1×1, 글자는 슬롯 밖에서 그린다.
    internal static class NodePrint
    {
        internal static GameObject Panel(Transform parent, float w, float h, float z, Color32 color)
        {
            var part = ModelMesh.Part(parent, "NodePaper", MaterialLibrary.Unlit(color, null, color.a < 255),
                m => m.Panel(0.04f, 0f));
            part.transform.localScale = new Vector3(w, h, 1f);
            part.transform.localPosition = Vector3.forward * z;
            return part;
        }

        internal static Vector3 Point(float angle, float radius) =>
            new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) * radius;

        internal static void Disc(ModelMesh m, Vector3 center, float radius, bool star = false)
        {
            int n = star ? 10 : 40;
            Vector3 Vertex(int i) => center + Point(i * 2f * Mathf.PI / n, star && i % 2 == 1 ? radius * 0.45f : radius);
            for (int i = 0; i < n; i++) m.Triangle(center, Vertex(i), Vertex(i + 1));
        }

        internal static void Stroke(ModelMesh m, Vector3 a, Vector3 b, float width)
        {
            var side = Vector3.Cross(Vector3.forward, b - a).normalized * (width * 0.5f);
            m.Quad(a + side, b + side, b - side, a - side);
        }

        internal static GameObject Back(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(null, "CircusPrint");
            var t = root.transform;
            Panel(t, 1f, 1f, 0f, ArtPalette.Ink);
            Panel(t, 0.97f, 0.98f, -0.001f, ArtPalette.Stripe);
            ModelMesh.Part(t, "NodeLattice", MaterialLibrary.Unlit(ArtPalette.Bone), m =>
            {
                // 사선을 인쇄 영역에서 잘라 모서리 밖으로 나가지 않게 한다.
                for (int sign = -1; sign <= 1; sign += 2)
                for (int i = -4; i <= 4; i++)
                {
                    float offset = i * 0.21f;
                    float left = Mathf.Max(-0.45f, -0.46f - offset);
                    float right = Mathf.Min(0.45f, 0.46f - offset);
                    Stroke(m, new Vector3(left, sign * (left + offset), 0f),
                        new Vector3(right, sign * (right + offset), 0f), 0.009f);
                }
            }).transform.localPosition = Vector3.back * 0.002f;
            var crest = PrimitiveFactory.Empty(t, "Crest", Vector3.back * 0.003f).transform;
            crest.localScale = new Vector3(1f, 5f / 7f, 1f);
            ModelMesh.Part(crest, "NodeSeal", MaterialLibrary.Unlit(ArtPalette.Mustard),
                m => Disc(m, Vector3.zero, 0.235f));
            ModelMesh.Part(crest, "NodeSealInset", MaterialLibrary.Unlit(ArtPalette.Rail),
                m => Disc(m, Vector3.zero, 0.201f)).transform.localPosition = Vector3.back * 0.001f;
            ModelMesh.Part(crest, "NodeStar", MaterialLibrary.Unlit(ArtPalette.Mustard),
                m => Disc(m, Vector3.zero, 0.176f, true)).transform.localPosition = Vector3.back * 0.002f;
            return root;
        }

        internal static void AddBack(Transform parent, ArtSlotCatalog catalog, float width, float height, float z)
        {
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardBackNode, Back);
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.CardBackNode, catalog, Vector3.forward * z);
            slot.transform.localScale = new Vector3(width, height, 1f);
        }
    }

    public sealed class NodeCardView : MonoBehaviour
    {
        public const float Width = 0.9f;
        public const float Height = 1.26f;
        private const float Depth = 0.02f;
        private Transform pivot;
        private GameObject front, back, glow, dim, ring;
        private TextMeshPro title;
        private Renderer trim;
        private readonly GameObject[] symbols = new GameObject[4];
        private bool highlighted;
        public bool IsFaceUp { get; private set; }

        public static NodeCardView Create(Transform parent, ArtSlotCatalog catalog, string name)
        {
            var root = PrimitiveFactory.Empty(parent, name);
            root.AddComponent<BoxCollider>().size = new Vector3(Width, Height, Depth);
            var view = root.AddComponent<NodeCardView>();
            view.Build(catalog);
            view.ShowBack();
            return view;
        }

        private void Build(ArtSlotCatalog catalog)
        {
            pivot = PrimitiveFactory.Empty(transform, "FlipPivot").transform;
            var edge = ModelMesh.Part(pivot, "NodeEdge", MaterialLibrary.Lit(ArtPalette.Rail), m => m.Panel(0.04f, 1f));
            edge.transform.localPosition = Vector3.back * (Depth / 2f);
            edge.transform.localScale = new Vector3(Width, Height, Depth);
            back = PrimitiveFactory.Empty(pivot, "Back", Vector3.forward * 0.011f);
            back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            NodePrint.AddBack(back.transform, catalog, Width, Height, 0f);
            front = PrimitiveFactory.Empty(pivot, "Face", Vector3.back * 0.011f);
            var t = front.transform;
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardFaceNode,
                slot => NodePrint.Panel(null, 1f, 1f, 0f, ArtPalette.Ink));
            var faceSlot = ArtResolver.CreateSlot(t, ArtSlotKeys.CardFaceNode, catalog);
            faceSlot.transform.localScale = new Vector3(Width, Height, 1f);
            trim = NodePrint.Panel(t, Width - 0.028f, Height - 0.028f, -0.002f, ArtPalette.Bone).GetComponent<Renderer>();
            if (faceSlot.FillKind == ArtFillKind.Placeholder)
            {
                NodePrint.Panel(t, Width - 0.078f, Height - 0.078f, -0.004f, ArtPalette.Bone);
                for (int i = 0; i < 4; i++)
                {
                    PrimitiveFactory.Quad(t, "PaperShade", new Vector2(Width - 0.1f, 0.05f),
                        MaterialLibrary.Unlit(ArtPalette.Darken(ArtPalette.Bone, 0.015f * (4 - i))),
                        new Vector3(0f, 0.55f - i * 0.05f, -0.005f));
                }
            }
            else trim.gameObject.SetActive(false);
            title = PrimitiveFactory.Text(t, "Kind", string.Empty, 1.53f, ArtPalette.Ink,
                new Vector3(0f, 0.46f, -0.009f), true);
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.CardIconNodeType,
                slot => PrimitiveFactory.Empty(null, "KindSymbols"));
            var icon = ArtResolver.CreateSlot(t, ArtSlotKeys.CardIconNodeType, catalog, Vector3.back * 0.008f);
            icon.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            for (int i = 0; icon.FillKind == ArtFillKind.Placeholder && i < symbols.Length; i++)
            {
                var kind = (NodeCardFace)i;
                symbols[i] = ModelMesh.Part(icon.Content.transform, "NodeSymbol" + kind, MaterialLibrary.Unlit(ColorFor(kind)),
                    m => DrawSymbol(m, kind));
                symbols[i].transform.localScale = Vector3.one / 0.6f;
            }
            glow = NodePrint.Panel(transform, Width + 0.07f, Height + 0.07f, 0.025f, ArtPalette.Candle);
            dim = NodePrint.Panel(transform, Width, Height, -0.03f, ArtPalette.WithAlpha(ArtPalette.Void, 0.42f));
            dim.SetActive(false);
            ring = ModelMesh.Part(transform, "NodeReveal", MaterialLibrary.Unlit(ArtPalette.Candle), m =>
            {
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI / 24f, b = (i + 1) * Mathf.PI / 24f;
                    m.Quad(NodePrint.Point(a, 0.47f), NodePrint.Point(a, 0.5f),
                        NodePrint.Point(b, 0.5f), NodePrint.Point(b, 0.47f));
                }
            });
            ring.transform.localPosition = Vector3.back * 0.035f;
        }

        private static Color32 ColorFor(NodeCardFace face)
        {
            switch (face)
            {
                case NodeCardFace.Event: return ArtPalette.Teal;
                case NodeCardFace.Elite: return ArtPalette.Stripe;
                case NodeCardFace.Boss: return ArtPalette.Blood;
                default: return ArtPalette.Mustard;
            }
        }

        private static void DrawSymbol(ModelMesh m, NodeCardFace face)
        {
            Vector3 P(float x, float y) => new Vector3(x, y, 0f);
            switch (face)
            {
                case NodeCardFace.GeneralBattle:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        NodePrint.Stroke(m, P(-s * 0.24f, -0.25f), P(s * 0.24f, 0.25f), 0.047f);
                        NodePrint.Stroke(m, P(-s * 0.23f, -0.09f), P(-s * 0.09f, -0.23f), 0.036f);
                    }
                    NodePrint.Disc(m, Vector3.zero, 0.138f);
                    break;
                case NodeCardFace.Event:
                    NodePrint.Disc(m, P(-0.07f, 0.02f), 0.235f, true);
                    NodePrint.Stroke(m, P(0.2f, 0.18f), P(0.2f, -0.055f), 0.06f);
                    NodePrint.Disc(m, P(0.2f, -0.14f), 0.035f);
                    break;
                case NodeCardFace.Elite:
                    for (int i = -1; i <= 1; i++)
                        m.Triangle(P(i * 0.15f - 0.095f, -0.14f), P(i * 0.26f, i == 0 ? 0.26f : 0.15f),
                            P(i * 0.15f + 0.095f, -0.14f));
                    NodePrint.Stroke(m, P(-0.24f, -0.19f), P(0.24f, -0.19f), 0.045f);
                    break;
                case NodeCardFace.Boss:
                    NodePrint.Disc(m, P(0f, -0.055f), 0.215f);
                    m.Triangle(P(-0.21f, 0f), P(-0.28f, 0.27f), P(-0.04f, 0.1f));
                    m.Triangle(P(0.04f, 0.1f), P(0.28f, 0.27f), P(0.21f, 0f));
                    break;
            }
        }

        private void SetFace(NodeCardFace face)
        {
            switch (face)
            {
                case NodeCardFace.Event: title.text = UiText.Get("node.kind.event", "이벤트"); break;
                case NodeCardFace.Elite: title.text = UiText.Get("node.kind.elite", "엘리트"); break;
                case NodeCardFace.Boss: title.text = UiText.Get("node.kind.boss", "보스"); break;
                default: title.text = UiText.Get("node.kind.general", "일반 전투"); break;
            }
            title.fontSize = 1.53f;
            var width = title.GetPreferredValues(title.text).x;
            if (width > Width * 0.82f) title.fontSize *= Width * 0.82f / width;
            title.color = ArtPalette.Ink; // 종류 색은 그림·테두리가 맡고 글자는 종이 위에서 읽히게 Ink
            trim.sharedMaterial = ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Unlit(ColorFor(face));
            for (int i = 0; i < symbols.Length; i++) if (symbols[i] != null) symbols[i].SetActive(i == (int)face);
        }

        private void ResetPose(bool up)
        {
            IsFaceUp = up;
            front.SetActive(up);
            back.SetActive(!up);
            pivot.localRotation = Quaternion.Euler(0f, up ? 0f : 180f, 0f);
            pivot.localPosition = Vector3.zero;
            ring.SetActive(false);
            glow.SetActive(highlighted);
        }

        public void ShowBack() => ResetPose(false);

        public void ShowFaceImmediate(NodeCardFace face)
        {
            SetFace(face);
            ResetPose(true);
        }

        public IEnumerator Flip(NodeCardFace face, float duration = 0.3f)
        {
            ShowBack();
            SetFace(face);
            glow.SetActive(false);
            yield return Tween.Run(duration, Ease.Linear, t =>
            {
                float turn = Mathf.Clamp01((t - 0.15f) / 0.85f);
                float angle = 180f * (1f - Ease.InOutCubic(turn));
                pivot.localPosition = Vector3.back * ((Width * 0.5f + 0.04f) * Mathf.Sin(angle * Mathf.Deg2Rad));
                pivot.localRotation = Quaternion.Euler(0f, angle, 0f);
                IsFaceUp = turn >= 0.5f;
                front.SetActive(IsFaceUp);
                back.SetActive(!IsFaceUp);
            });
            ResetPose(true);
            ring.SetActive(true);
            glow.SetActive(true);
            yield return Tween.Run(0.2f, Ease.OutCubic, t =>
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.48f, 0.86f, t));
            ring.SetActive(false);
            glow.SetActive(highlighted);
        }

        public void SetHighlight(bool value)
        {
            highlighted = value;
            glow.SetActive(value);
        }

        public void SetDim(bool value) => dim.SetActive(value);
    }
}
