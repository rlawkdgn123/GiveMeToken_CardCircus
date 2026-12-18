using System.Collections;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 방어도 방패 표시(ART_BIBLE §6.13): Teal 방패 도형 + 숫자. 플레이어는 체력 간판 오른쪽 위, 적은 적 정보 간판 인력 숫자 오른쪽에 하나씩 단다.
    /// 숫자는 호출하는 쪽이 코어 값(BattleState.PlayerBlock·EnemyBlock, 사용 기록의 OwnBlockAfter·OpponentBlockAfter 등)을 그대로 넘긴다.
    /// 화면은 더하거나 빼지 않는다. 0이면 방패를 숨긴다. 값이 바뀌면 0.15초 튀고 팝업(「+n」「막음 n」 등)은 호출하는 쪽이 문구를 정한다.
    /// </summary>
    public sealed class BlockBadgeView : MonoBehaviour
    {
        private const float PopDuration = 0.15f;
        private const float PopScale = 0.3f;

        private Transform visual;
        private BigNumberText valueText;
        private float size;

        /// <summary>방패가 지금 보이는가(값 &gt; 0).</summary>
        public bool IsShown => visual != null && visual.gameObject.activeSelf;

        /// <summary>팝업이 뜨는 기준점(월드, 방패 위).</summary>
        public Vector3 FloatAnchor => transform.TransformPoint(new Vector3(0f, size * 0.6f, -0.05f));

        public static BlockBadgeView Create(Transform parent, string name, Vector3 localPosition, float size = 0.5f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var view = go.AddComponent<BlockBadgeView>();
            view.Build(size);
            return view;
        }

        private void Build(float badgeSize)
        {
            size = badgeSize;
            visual = PrimitiveFactory.Empty(transform, "Visual").transform;
            KindGlyphs.Shield(visual, "Rim", ArtPalette.Bone, Vector3.zero, size);
            KindGlyphs.Shield(visual, "Body", ArtPalette.Teal, new Vector3(0f, 0f, -0.004f), size * 0.84f);
            var number = PrimitiveFactory.Text(visual, "Value", "0", 2.6f, ArtPalette.Bone,
                new Vector3(0f, size * 0.07f, -0.012f), true);
            valueText = number.gameObject.AddComponent<BigNumberText>();
            visual.gameObject.SetActive(false);
        }

        /// <summary>값을 바로 보인다(0 이하면 숨김). 연출 사이의 기준 상태·카드가 끝난 뒤의 코어 값 동기화에 쓴다.</summary>
        public void Show(BigInteger value)
        {
            var visible = value.Sign > 0;
            visual.gameObject.SetActive(visible);
            visual.localScale = Vector3.one;
            if (visible) valueText.Show(value, size * 10f * 0.5f, ArtPalette.Bone, true, size * 0.62f);
        }

        /// <summary>
        /// 값이 바뀌는 순간: 코어가 준 새 값을 보이고 팝업 문구를 띄우며 0.15초 튄다(방패가 사라지는 0이면 튀지 않음).
        /// 팝업 문구와 색은 호출하는 쪽이 정한다(증가 Teal, 감소 BoneDim, 막음 BoneDim).
        /// </summary>
        public IEnumerator Bump(BigInteger shownAfter, string popup, Color popupColor, float pace = 1f)
        {
            Show(shownAfter);
            if (!string.IsNullOrEmpty(popup))
                FloatingText.Spawn(this, transform, popup, popupColor, FloatAnchor, CameraPose.BattlePitch, 2.8f, 0.8f);
            if (shownAfter.Sign <= 0) yield break;
            yield return Tween.Run(PopDuration * pace, Ease.OutCubic,
                t => visual.localScale = Vector3.one * (1f + PopScale * Mathf.Sin(t * Mathf.PI)));
            visual.localScale = Vector3.one;
        }

        /// <summary>방패가 줄어 사라진다(적 턴 시작의 적 방어도, 적 턴 뒤의 내 방어도). 숫자 팝업 없음.</summary>
        public IEnumerator Vanish(float pace = 1f)
        {
            if (!IsShown) yield break;
            yield return Tween.Run(0.2f * pace, Ease.OutCubic, t => visual.localScale = Vector3.one * (1f - t));
            visual.gameObject.SetActive(false);
            visual.localScale = Vector3.one;
        }
    }
}
