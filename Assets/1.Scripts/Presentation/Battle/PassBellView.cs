using System;
using System.Collections;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 행동 패스 사물(ART_BIBLE §6.5, 슬롯 Table.PassObject). 임시안은 놋쇠 서비스 벨이며 확정 사물이 아니다.
    /// 누르면 Clicked 이벤트만 낸다. 패스 규칙 처리는 호출하는 쪽이 RunProgression.Pass()로 한다.
    /// </summary>
    public sealed class PassBellView : MonoBehaviour
    {
        private const float Diameter = 0.9f;

        private Camera cam;
        private Transform bell;
        private TextMeshPro plate;
        private GameObject glow;
        private bool interactable = true;
        private bool hovered;

        public event Action Clicked;
        public bool Interactable => interactable;

        public static PassBellView Create(Transform parent, Camera camera, ArtSlotCatalog catalog, Vector3 worldPosition, float pitchDegrees)
        {
            var go = new GameObject("PassBell");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            var view = go.AddComponent<PassBellView>();
            view.cam = camera;
            view.Build(catalog, pitchDegrees);
            return view;
        }

        private void Build(ArtSlotCatalog catalog, float pitch)
        {
            // 사용 가능 표시: 받침 아래 Candle 원판(테두리 점등 대용)
            glow = PrimitiveFactory.Cylinder(transform, "Glow", Diameter * 1.25f, 0.01f,
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Candle, 0.55f), null, true), new Vector3(0f, 0.005f, 0f));

            var slot = ArtResolver.CreateSlot(transform, ArtSlotKeys.TablePassObject, catalog);
            slot.transform.localScale = Vector3.one * Diameter;
            bell = slot.transform;

            plate = PrimitiveFactory.Text(transform, "Plate", UiText.Get("battle.pass", "넘기기"), 2.6f, ArtPalette.Bone,
                new Vector3(0f, Diameter * 1.15f, 0f), true); // 명판 글자는 벨 위에(앞에 두면 버림 더미와 겹침)
            plate.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            // 명판 바탕(§6.5): 글자 뒤 Soot 판 + Mustard 테두리. 글자보다 살짝 뒤(+Z)에 둔다.
            var frame = PrimitiveFactory.Quad(plate.transform, "PlateFrame", new Vector2(1.25f, 0.42f),
                MaterialLibrary.Unlit(ArtPalette.Mustard), new Vector3(0f, 0f, 0.02f));
            frame.transform.localRotation = Quaternion.identity;
            PrimitiveFactory.Quad(frame.transform, "PlateBack", new Vector2(0.95f, 0.85f),
                MaterialLibrary.Unlit(ArtPalette.Soot), new Vector3(0f, 0f, -0.005f));

            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, Diameter * 0.35f, 0f);
            box.size = new Vector3(Diameter, Diameter * 0.7f, Diameter);
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            glow.SetActive(value);
            plate.color = value ? (Color)ArtPalette.Bone : ArtPalette.BoneDim;
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || cam == null) return;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            hovered = Physics.Raycast(ray, out var hit, 200f) && hit.collider.gameObject == gameObject;
            plate.fontStyle = hovered && interactable ? FontStyles.Bold | FontStyles.Underline : FontStyles.Bold;
            if (hovered && interactable && mouse.leftButton.wasPressedThisFrame) Clicked?.Invoke();
        }

        /// <summary>눌림: 꼭지가 살짝 눌리고 벨이 짧게 흔들린다.</summary>
        public IEnumerator PlayRing()
        {
            var start = bell.localPosition;
            yield return Tween.Run(0.06f, Ease.OutCubic, t => bell.localPosition = start + new Vector3(0f, -0.03f * t, 0f));
            yield return Tween.Run(0.1f, Ease.OutCubic, t => bell.localPosition = start + new Vector3(0f, -0.03f * (1f - t), 0f));
            bell.localPosition = start;
            yield return Tween.Shake(bell, 0.03f, 0.25f);
        }
    }
}
