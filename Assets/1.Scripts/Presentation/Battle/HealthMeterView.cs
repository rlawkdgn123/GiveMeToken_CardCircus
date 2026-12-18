using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 내 체력 간판(ART_BIBLE §6.11, 슬롯 Table.HealthMeter). 체력은 자원이라 비용 지불·피격·승리 보상이 모두 여기 숫자로 보인다.
    /// 숫자는 호출하는 쪽이 코어 값(BattleState.PlayerHealth, CardPlayPreview.HealthAfterPayment)을 그대로 넘긴다. 화면은 계산하지 않는다.
    /// </summary>
    public sealed class HealthMeterView : MonoBehaviour
    {
        public const float Width = 2.0f;
        public const float Height = 1.35f;

        private BigNumberText valueText;
        private TextMeshPro previewText;
        private BlockBadgeView block;

        /// <summary>내 방어도 방패(ART_BIBLE §6.13). 0이면 숨는다. 값은 코어 PlayerBlock 계열을 호출 쪽이 넘긴다.</summary>
        public BlockBadgeView Block => block;

        public static HealthMeterView Create(Transform parent, ArtSlotCatalog catalog, Vector3 worldPosition, float cameraPitchDegrees)
        {
            var go = new GameObject("HealthMeter");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.rotation = Quaternion.Euler(cameraPitchDegrees, 0f, 0f); // 화면과 평행
            var view = go.AddComponent<HealthMeterView>();
            view.Build(catalog);
            return view;
        }

        private void Build(ArtSlotCatalog catalog)
        {
            var board = ArtResolver.CreateSlot(transform, ArtSlotKeys.TableHealthMeter, catalog);
            board.transform.localScale = new Vector3(Width, Height, 1f);

            PrimitiveFactory.Text(transform, "Label", UiText.Get("battle.health", "체력"), 2.2f, ArtPalette.BoneDim,
                new Vector3(0f, Height * 0.3f, -0.02f), true);
            var value = PrimitiveFactory.Text(transform, "Value", "0", 6f, ArtPalette.Candle,
                new Vector3(0f, -Height * 0.1f, -0.02f), true);
            valueText = value.gameObject.AddComponent<BigNumberText>();

            // 결제 미리보기: 간판 위쪽에 「체력 12 → 9」. 사망이면 Blood.
            previewText = PrimitiveFactory.Text(transform, "Preview", string.Empty, 2.2f, ArtPalette.Bone,
                new Vector3(0f, Height * 0.5f + 0.3f, -0.02f), true);
            previewText.gameObject.SetActive(false);
            // 방어도 방패: 간판 오른쪽 위 모서리(결제 미리보기 글자 오른쪽).
            block = BlockBadgeView.Create(transform, "PlayerBlock", new Vector3(Width * 0.5f - 0.05f, Height * 0.5f + 0.2f, -0.03f), 0.55f);
            Show(0);
        }

        public void Show(BigInteger value) =>
            valueText.Show(value, Height * 10f * 0.5f, value.Sign > 0 ? (Color)ArtPalette.Candle : ArtPalette.Blood);

        /// <summary>현재 → 결제 후 값(코어가 준 값). 0 이하는 부호 그대로 표시한다.</summary>
        public void ShowPreview(BigInteger current, BigInteger afterPayment, bool fatal)
        {
            previewText.text = UiText.Format("battle.health.preview", "체력 {0} → {1}",
                BigNumberFormat.ToText(current), BigNumberFormat.ToText(afterPayment));
            previewText.color = fatal ? ArtPalette.Blood : (Color)ArtPalette.Bone;
            previewText.gameObject.SetActive(true);
        }

        public void HidePreview() => previewText.gameObject.SetActive(false);

        /// <summary>숫자 위로 뜨는 증감 표시 기준점(월드).</summary>
        public Vector3 FloatAnchor => transform.TransformPoint(new Vector3(0f, Height * 0.5f, -0.1f));
    }
}
