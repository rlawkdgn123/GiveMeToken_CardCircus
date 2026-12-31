using System.Collections;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Progression
{
    public enum PackState { Available, Locked }

    /// <summary>팩 중앙이 원점이고 앞면은 -Z다. 팩의 이동·기울기는 화면이 루트에 적용한다.</summary>
    public sealed class CardPackView : MonoBehaviour
    {
        public const float Width = NodeCardView.Width * 1.3f;
        public const float Height = NodeCardView.Height * 1.3f;
        private const float Depth = 0.4f;
        private const float LidHeight = 0.14f;
        private const float RimY = Height * 0.5f - LidHeight;
        private const float FrontZ = -Depth * 0.5f;
        private Transform body, hinge;
        private GameObject glow, locked;
        private BoxCollider hitBox;
        private PackState state;
        private float lidAngle;

        // 경첩이 돌아가도 카드는 상자 입구에서 나온다.
        public Vector3 CardSpawnPoint => body.TransformPoint(new Vector3(0f, RimY - 0.035f, 0f));

        public static CardPackView Create(Transform parent, ArtSlotCatalog catalog, int chapter)
        {
            var root = PrimitiveFactory.Empty(parent, "ChapterPack[" + chapter + "]");
            var view = root.AddComponent<CardPackView>();
            view.Build(catalog, chapter);
            view.SetState(PackState.Available);
            return view;
        }

        private void Build(ArtSlotCatalog catalog, int chapter)
        {
            hitBox = gameObject.AddComponent<BoxCollider>();
            hitBox.size = new Vector3(Width, Height, Depth);
            body = PrimitiveFactory.Empty(transform, "PackBody").transform;
            var rail = MaterialLibrary.Lit(ArtPalette.Rail);
            float wallHeight = Height - LidHeight;
            float centerY = -LidHeight * 0.5f;
            const float wall = 0.045f;
            for (int s = -1; s <= 1; s += 2)
            {
                PrimitiveFactory.Cube(body, "Side", new Vector3(wall, wallHeight, Depth), rail,
                    new Vector3(s * (Width - wall) * 0.5f, centerY, 0f));
                PrimitiveFactory.Cube(body, "Cover", new Vector3(Width - 2f * wall, wallHeight, wall), rail,
                    new Vector3(0f, centerY, s * (Depth - wall) * 0.5f));
            }
            PrimitiveFactory.Cube(body, "Inside", new Vector3(Width - 2f * wall, wall, Depth - 2f * wall),
                MaterialLibrary.Lit(ArtPalette.Void), new Vector3(0f, RimY - 0.12f, 0f));
            var print = PrimitiveFactory.Empty(body, "PackPrint", new Vector3(0f, centerY, FrontZ)).transform;
            NodePrint.AddBack(print, catalog, Width - 0.06f, wallHeight - 0.05f, -0.003f);

            // 글자는 무늬와 분리하고 대비가 일정한 띠 위에 둔다.
            var band = PrimitiveFactory.Empty(print, "ChapterBand", new Vector3(0f, -0.43f, -0.015f)).transform;
            NodePrint.Panel(band, Width - 0.1f, 0.32f, 0f, ArtPalette.Mustard);
            NodePrint.Panel(band, Width - 0.13f, 0.29f, -0.003f, ArtPalette.Soot);
            var label = PrimitiveFactory.Text(band, "Chapter", UiText.Format("chapter.pack", "챕터 {0}", chapter),
                2.45f, ArtPalette.Bone, Vector3.back * 0.008f, true);
            var textWidth = label.GetPreferredValues(label.text).x;
            if (textWidth > Width - 0.2f) label.fontSize *= (Width - 0.2f) / textWidth;

            hinge = PrimitiveFactory.Empty(body, "Hinge", new Vector3(0f, RimY, Depth * 0.5f)).transform;
            PrimitiveFactory.Cube(hinge, "Lid", new Vector3(Width, LidHeight, Depth), rail,
                new Vector3(0f, LidHeight * 0.5f, -Depth * 0.5f));
            PrimitiveFactory.Cube(hinge, "LidTrim", new Vector3(Width - 0.04f, 0.022f, 0.008f),
                MaterialLibrary.Lit(ArtPalette.Mustard), new Vector3(0f, 0.038f, -Depth));
            PrimitiveFactory.Cube(hinge, "Clasp", new Vector3(0.15f, 0.095f, 0.025f),
                MaterialLibrary.Lit(ArtPalette.Mustard), new Vector3(0f, 0.02f, -Depth - 0.01f));

            glow = NodePrint.Panel(body, Width + 0.08f, Height + 0.08f, FrontZ + 0.002f, ArtPalette.Candle);
            locked = PrimitiveFactory.Empty(body, "Locked", Vector3.forward * (FrontZ - 0.04f));
            NodePrint.Panel(locked.transform, Width, Height, 0f, ArtPalette.WithAlpha(ArtPalette.BoneDim, 0.72f));
            // 교차선은 장 제목보다 위에서 끝난다.
            for (int s = -1; s <= 1; s += 2)
            {
                var chain = PrimitiveFactory.Empty(locked.transform, "Chain",
                    new Vector3(0f, 0.14f, -0.01f - s * 0.004f)).transform;
                chain.localRotation = Quaternion.Euler(0f, 0f, s * 46f);
                PrimitiveFactory.Quad(chain, "Iron", new Vector2(1.36f, 0.07f), MaterialLibrary.Unlit(ArtPalette.Ink));
                for (int i = -6; i <= 6; i++)
                    PrimitiveFactory.Quad(chain, "Link", new Vector2(0.061f, 0.026f),
                        MaterialLibrary.Unlit(ArtPalette.BoneDim), new Vector3(i * 0.1f, 0f, -0.002f));
            }
        }

        public void SetState(PackState value)
        {
            state = value;
            locked.SetActive(value == PackState.Locked);
            SetHover(false);
        }

        public void SetHover(bool value)
        {
            bool raised = value && state == PackState.Available;
            glow.SetActive(raised);
            body.localPosition = raised ? Vector3.back * 0.08f : Vector3.zero;
            hitBox.center = body.localPosition;
        }

        private IEnumerator MoveLid(float angle, float duration)
        {
            float start = lidAngle;
            yield return Tween.Run(duration, Ease.OutCubic, t =>
            {
                lidAngle = Mathf.Lerp(start, angle, t);
                hinge.localRotation = Quaternion.Euler(lidAngle, 0f, 0f);
            });
        }

        public IEnumerator OpenLid(float duration = 0.25f) => MoveLid(-105f, duration);
        public IEnumerator CloseLid(float duration = 0.25f) => MoveLid(0f, duration);
    }
}
