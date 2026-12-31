using Game.Presentation.Art;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 테이블 사물 앞에 놓는 이름 명판(ART_BIBLE §6.6 「사물과 정보판」). 누를 수 있는 사물의 이름만 적고,
    /// 상태·수치를 보여 주는 정보판과 구분되도록 사물 바로 앞 테이블에 눕혀 둔다. 호버하면 글자가 Candle로 바뀐다.
    /// </summary>
    public sealed class TableNameplate : MonoBehaviour
    {
        private TextMeshPro label;
        private Color normal;

        public Vector2 Size { get; private set; }

        /// <param name="foot">명판 앞 아래 모서리 중앙(월드). </param>
        /// <param name="textRight">오른쪽에 비워 둘 폭(가격 동전 자리).</param>
        public static TableNameplate Create(Transform parent, string name, Vector3 foot, float tilt, Vector2 size,
            string text, float textRight = 0f)
        {
            var root = PrimitiveFactory.Empty(parent, name).transform;
            root.position = foot;
            root.rotation = Quaternion.Euler(tilt, 0f, 0f);
            var plate = root.gameObject.AddComponent<TableNameplate>();
            plate.Size = size;
            PanelModels.Create(root, "Plate", size, new Vector3(0f, size.y * 0.5f, 0f), ArtPalette.Soot, 0.07f);
            var width = size.x * 0.9f - textRight;
            plate.label = PrimitiveFactory.Text(root, "Name", text, size.y * 5.6f, ArtPalette.Bone,
                new Vector3(-textRight * 0.5f, size.y * 0.5f, -0.02f), true);
            plate.label.rectTransform.sizeDelta = new Vector2(width, size.y * 0.86f);
            plate.label.enableAutoSizing = true;
            plate.label.fontSizeMin = 0.8f;
            plate.label.fontSizeMax = size.y * 5.6f;
            plate.normal = ArtPalette.Bone;
            return plate;
        }

        public void SetText(string text) => label.text = text;

        /// <summary>쓸 수 없는 사물은 이름을 흐리게 한다(눌러서 이유는 볼 수 있다).</summary>
        public void SetEnabled(bool value)
        {
            normal = value ? ArtPalette.Bone : ArtPalette.BoneDim;
            label.color = normal;
        }

        public void SetHighlighted(bool value) => label.color = value ? (Color)ArtPalette.Candle : normal;
    }
}
