using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 드로우·버림 더미(§6.2, §8.5). 카드 단면을 장수만큼 쌓고 장수는 위 텍스트로 보인다.
    /// 장수는 호출하는 쪽이 전투 상태(DrawCount, DiscardPile.Count)에서 받아 넘긴다.
    /// </summary>
    public sealed class PileView : MonoBehaviour
    {
        private ArtSlot slot;
        private ArtSlot back;
        private Transform countTag;
        private TextMeshPro countText;

        public int Count { get; private set; } = -1;

        public static PileView Create(Transform parent, string slotKey, ArtSlotCatalog catalog, Vector3 position, float pitchDegrees)
        {
            var go = new GameObject($"Pile[{slotKey}]");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var view = go.AddComponent<PileView>();
            view.slot = ArtResolver.CreateSlot(go.transform, slotKey, catalog);
            if (slotKey == ArtSlotKeys.TableDeckDraw && view.slot.FillKind == ArtFillKind.Placeholder)
            {
                view.back = ArtResolver.CreateSlot(go.transform, ArtSlotKeys.CardBackBattle, catalog);
                view.back.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                view.back.transform.localScale = new Vector3(CardView.Width, CardView.Height, 1f);
            }
            view.countTag = PrimitiveFactory.Empty(go.transform, "CountTag").transform;
            view.countTag.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            var plate = ModelMesh.Part(view.countTag, "CountPlate", MaterialLibrary.Unlit(ArtPalette.Soot), m => m.Panel(0.16f, 0f));
            plate.transform.localScale = new Vector3(0.7f, 0.42f, 1f);
            // 장수 숫자는 슬롯 밖 별도 텍스트. 카메라를 향해 기울여 읽히게 한다.
            view.countText = PrimitiveFactory.Text(view.countTag, "Count", "0", 3f, ArtPalette.Bone, Vector3.back * 0.01f, true);
            view.countText.transform.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            view.SetCount(0);
            return view;
        }

        public void SetCount(int count)
        {
            if (count == Count) return;
            Count = count;
            var height = count * CardView.Thickness;
            slot.gameObject.SetActive(count > 0);
            if (back != null)
            {
                back.gameObject.SetActive(count > 0);
                back.transform.localPosition = Vector3.up * (height + 0.002f);
            }
            slot.transform.localScale = new Vector3(CardView.Width, height, CardView.Height);
            countText.text = BigNumberFormat.ToText(count);
            countTag.localPosition = new Vector3(0f, height + 0.24f, -0.4f);
        }
    }
}
