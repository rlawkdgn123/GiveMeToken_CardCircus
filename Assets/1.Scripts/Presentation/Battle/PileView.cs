using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 드로우·버림 더미(§6.2, §8.5). 카드 크기의 직육면체를 장수만큼 쌓고 장수는 위 텍스트로 보인다.
    /// 장수는 호출하는 쪽이 전투 상태(DrawCount, DiscardPile.Count)에서 받아 넘긴다.
    /// </summary>
    public sealed class PileView : MonoBehaviour
    {
        private const float PerCard = 0.03f;
        private const float MinHeight = 0.04f;
        private const float MaxHeight = 0.9f;

        private ArtSlot slot;
        private TextMeshPro countText;

        public int Count { get; private set; } = -1;

        public static PileView Create(Transform parent, string slotKey, ArtSlotCatalog catalog, Vector3 position, float pitchDegrees)
        {
            var go = new GameObject($"Pile[{slotKey}]");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var view = go.AddComponent<PileView>();
            view.slot = ArtResolver.CreateSlot(go.transform, slotKey, catalog);
            // 장수 숫자는 슬롯 밖 별도 텍스트. 카메라를 향해 기울여 읽히게 한다.
            view.countText = PrimitiveFactory.Text(go.transform, "Count", "0", 3f, ArtPalette.Bone, new Vector3(0f, 0.6f, -0.3f), true);
            view.countText.transform.rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            view.SetCount(0);
            return view;
        }

        public void SetCount(int count)
        {
            if (count == Count) return;
            Count = count;
            var height = Mathf.Clamp(count * PerCard, MinHeight, MaxHeight);
            slot.transform.localScale = new Vector3(CardView.Width, height, CardView.Height);
            countText.text = BigNumberFormat.ToText(count);
            countText.transform.localPosition = new Vector3(0f, height + 0.35f, -0.2f);
        }
    }
}
