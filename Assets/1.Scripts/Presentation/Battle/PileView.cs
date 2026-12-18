using System;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 드로우·버림 더미(§6.2, §8.5). 빈 자리 받침과 이름 명판은 늘 보이고, 카드 더미 모형은 1장 이상일 때만 쌓인다.
    /// 장수는 호출하는 쪽이 전투 상태(DrawCount, DiscardPile.Count)에서 받아 넘긴다.
    /// 누르면 Clicked만 낸다(목록 열기는 호출 쪽). 호버는 PassBellView처럼 마우스 레이캐스트로 판정한다.
    /// </summary>
    public sealed class PileView : MonoBehaviour
    {
        private const float TrayScale = 1.1f;
        private const float TrayTop = 0.014f;
        private const float NamePlateWidth = 1.4f;
        private const float NamePlateHeight = 0.3f;

        private Camera cam;
        private ArtSlot slot;
        private ArtSlot back;
        private Transform countTag;
        private TextMeshPro countText;
        private TextMeshPro nameText;
        private GameObject hoverRim;
        private BoxCollider hitBox;
        private bool interactable = true;
        private bool hovered;

        public event Action Clicked;
        public int Count { get; private set; } = -1;
        public bool Interactable => interactable;
        public bool IsHovered => hovered;

        /// <summary>더미 맨 위 카드의 월드 위치(손패 교체 연출에서 카드가 날아가 앉거나 떠나는 자리). 지금 장수 기준이다.</summary>
        public Vector3 TopPoint => transform.TransformPoint(Vector3.up * (TrayTop + Mathf.Max(0, Count) * CardView.Thickness + 0.02f));

        public static PileView Create(Transform parent, string slotKey, ArtSlotCatalog catalog, Vector3 position, float pitchDegrees,
            Camera camera = null, bool showName = true)
        {
            var go = new GameObject($"Pile[{slotKey}]");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var view = go.AddComponent<PileView>();
            view.cam = camera;
            view.BuildSpot();
            view.slot = ArtResolver.CreateSlot(go.transform, slotKey, catalog, Vector3.up * TrayTop);
            if (slotKey == ArtSlotKeys.TableDeckDraw && view.slot.FillKind == ArtFillKind.Placeholder)
            {
                view.back = ArtResolver.CreateSlot(go.transform, ArtSlotKeys.CardBackBattle, catalog);
                view.back.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                view.back.transform.localScale = new Vector3(CardView.Width, CardView.Height, 1f);
            }
            view.countTag = PrimitiveFactory.Empty(go.transform, "CountTag").transform;
            view.countTag.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            PanelModels.Create(view.countTag, "CountPlate", new Vector2(0.7f, 0.42f), Vector3.zero,
                ArtPalette.Soot, 0.055f);
            // 장수 숫자는 슬롯 밖 별도 텍스트. 카메라를 향해 기울여 읽히게 한다.
            view.countText = PrimitiveFactory.Text(view.countTag, "Count", "0", 3f, ArtPalette.Bone, Vector3.back * 0.01f, true);
            view.countText.transform.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);

            // 이름 명판은 숫자 명판 바로 위에 붙여 더미와 함께 오르내린다(앞은 레일, 뒤는 체력 간판이라 여유가 없다).
            // 적 덱·적 버린 더미(N45)는 이름 없이 장수만 보인다(showName = false).
            if (showName)
            {
                var nameY = 0.21f + 0.03f + NamePlateHeight * 0.5f;
                PanelModels.Create(view.countTag, "NamePlate", new Vector2(NamePlateWidth, NamePlateHeight),
                    new Vector3(0f, nameY, 0f), ArtPalette.Rail, 0.05f);
                var name = slotKey == ArtSlotKeys.TableDeckDraw
                    ? UiText.Get("battle.pile.draw", "드로우 더미")
                    : UiText.Get("battle.pile.discard", "버린 더미");
                view.nameText = PrimitiveFactory.Text(view.countTag, "Name", name, 1.7f, ArtPalette.Bone,
                    new Vector3(0f, nameY, -0.01f), true);
                var width = view.nameText.GetPreferredValues(view.nameText.text).x;
                var maxWidth = NamePlateWidth * 0.88f;
                if (width > maxWidth) view.nameText.fontSize *= maxWidth / width;
            }

            view.SetCount(0);
            view.SetHovered(false);
            return view;
        }

        /// <summary>빈 자리 받침: 얕은 홈 판과 BoneDim 점선 테두리, 호버용 Candle 테. 장수와 무관하게 늘 켠다.</summary>
        private void BuildSpot()
        {
            var spot = PrimitiveFactory.Empty(transform, "EmptySpot").transform;
            var w = CardView.Width * TrayScale;
            var h = CardView.Height * TrayScale;

            hoverRim = ModelMesh.Part(spot, "PileHoverRim", MaterialLibrary.Unlit(ArtPalette.Candle), m => m.Panel(0.08f, 0f));
            hoverRim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hoverRim.transform.localPosition = Vector3.up * 0.004f;
            hoverRim.transform.localScale = new Vector3(w + 0.16f, h + 0.16f, 1f);

            var frame = ModelMesh.Part(spot, "PileTrayFrame", MaterialLibrary.Lit(ArtPalette.Rail, 0.25f), m => m.Panel(0.07f, 1f));
            frame.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            frame.transform.localPosition = Vector3.up * (TrayTop - 0.007f);
            frame.transform.localScale = new Vector3(w + 0.08f, h + 0.08f, 0.03f);

            // 홈 바닥은 테두리보다 살짝 낮고 어둡다.
            var bed = ModelMesh.Part(spot, "PileTrayBed", MaterialLibrary.Lit(ArtPalette.FeltDeep, 0.05f), m => m.Panel(0.06f, 0f));
            bed.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bed.transform.localPosition = Vector3.up * (TrayTop - 0.003f);
            bed.transform.localScale = new Vector3(w - 0.06f, h - 0.06f, 1f);

            AddDashes(spot, w - 0.16f, h - 0.16f, TrayTop + 0.001f);

            hitBox = gameObject.AddComponent<BoxCollider>();
        }

        private static void AddDashes(Transform parent, float width, float depth, float y)
        {
            const float dash = 0.14f;
            const float step = 0.26f;
            const float thickness = 0.025f;
            var material = MaterialLibrary.Unlit(ArtPalette.BoneDim);
            var across = Mathf.Max(1, Mathf.FloorToInt(width / step));
            var along = Mathf.Max(1, Mathf.FloorToInt(depth / step));
            for (var i = 0; i < across; i++)
            {
                var x = -width * 0.5f + width * (i + 0.5f) / across;
                PrimitiveFactory.Quad(parent, "Dash", new Vector2(dash, thickness), material, new Vector3(x, y, depth * 0.5f), true);
                PrimitiveFactory.Quad(parent, "Dash", new Vector2(dash, thickness), material, new Vector3(x, y, -depth * 0.5f), true);
            }
            for (var i = 0; i < along; i++)
            {
                var z = -depth * 0.5f + depth * (i + 0.5f) / along;
                PrimitiveFactory.Quad(parent, "Dash", new Vector2(thickness, dash), material, new Vector3(width * 0.5f, y, z), true);
                PrimitiveFactory.Quad(parent, "Dash", new Vector2(thickness, dash), material, new Vector3(-width * 0.5f, y, z), true);
            }
        }

        public void SetCount(int count)
        {
            if (count == Count) return;
            Count = count;
            var height = Mathf.Max(0, count) * CardView.Thickness;
            slot.gameObject.SetActive(count > 0);
            if (back != null)
            {
                back.gameObject.SetActive(count > 0);
                back.transform.localPosition = Vector3.up * (TrayTop + height + 0.002f);
            }
            slot.transform.localScale = new Vector3(CardView.Width, height, CardView.Height);
            countText.text = BigNumberFormat.ToText(count);
            countTag.localPosition = new Vector3(0f, TrayTop + height + 0.24f, -0.4f);

            // 누르는 영역 = 받침 전체 + 쌓인 높이.
            var top = TrayTop + height + 0.1f;
            hitBox.size = new Vector3(CardView.Width * TrayScale + 0.1f, top, CardView.Height * TrayScale + 0.1f);
            hitBox.center = new Vector3(0f, top * 0.5f, 0f);
        }

        /// <summary>목록 열기 같은 입력을 받을지(연출 중에는 끈다).</summary>
        public void SetInteractable(bool value)
        {
            interactable = value;
            if (!value) SetHovered(false);
        }

        private void SetHovered(bool value)
        {
            hovered = value;
            hoverRim.SetActive(value);
            if (nameText == null) return;
            nameText.fontStyle = value ? FontStyles.Bold | FontStyles.Underline : FontStyles.Bold;
            nameText.color = value ? (Color)ArtPalette.Candle : ArtPalette.Bone;
        }

        private void Update()
        {
            if (cam == null) cam = Camera.main;
            var mouse = Mouse.current;
            if (mouse == null || cam == null || !interactable)
            {
                if (hovered) SetHovered(false);
                return;
            }

            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var over = Physics.Raycast(ray, out var hit, 200f) && hit.collider.GetComponentInParent<PileView>() == this;
            if (over != hovered) SetHovered(over);
            if (over && mouse.leftButton.wasPressedThisFrame) Clicked?.Invoke();
        }
    }
}
