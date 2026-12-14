using System.Collections;
using System.Collections.Generic;
using BigInteger = System.Numerics.BigInteger;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 주사위 한 개의 화면 표현(ART_BIBLE §6.3). 점이 아니라 아라비아 숫자로 실제 값을 그대로 보인다.
    /// 카메라가 비스듬히 내려다보므로 보이는 두 면(윗면·앞면)에 같은 숫자를 쓴다.
    /// 0은 Blood 숫자 + 어두운 바탕, 그 주사위의 최댓값 면은 어두운 호박색 숫자. 규칙은 계산하지 않는다.
    /// </summary>
    public sealed class DieView : MonoBehaviour
    {
        public const float Size = 0.675f; // 카드 폭의 약 0.45배

        private const float FaceInset = 0.92f;
        private const float TextFaceHeight = Size * 10f * FaceInset; // TMP 글꼴 크기 단위(월드 높이 × 10)

        private GameObject zeroTop;
        private GameObject zeroFront;
        private BigNumberText topText;
        private BigNumberText frontText;
        private Vector3 restPosition;

        public bool HasValue { get; private set; }
        public BigInteger Value { get; private set; }

        public static DieView Create(Transform parent, ArtSlotCatalog catalog, string name, Vector3 worldPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition + new Vector3(0f, Size * 0.5f, 0f);
            var view = go.AddComponent<DieView>();
            view.Build(catalog);
            return view;
        }

        private void Build(ArtSlotCatalog catalog)
        {
            restPosition = transform.localPosition;

            var body = ArtResolver.CreateSlot(transform, ArtSlotKeys.DiceBody, catalog);
            body.transform.localScale = Vector3.one * Size;

            // 윗면: 위를 보게 눕힌 면 판 + 숫자. 앞면: 카메라 쪽(-Z) 면 판 + 숫자.
            var top = ArtResolver.CreateSlot(transform, ArtSlotKeys.DiceFace, catalog, new Vector3(0f, Size * 0.5f + 0.002f, 0f));
            top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            top.transform.localScale = new Vector3(Size * FaceInset, Size * FaceInset, 1f);

            var front = ArtResolver.CreateSlot(transform, ArtSlotKeys.DiceFace, catalog, new Vector3(0f, 0f, -Size * 0.5f - 0.002f));
            front.transform.localScale = new Vector3(Size * FaceInset, Size * FaceInset, 1f);

            // 0일 때 바탕을 한 단계 어둡게: 슬롯 내용과 무관하게 동작하도록 반투명 덮개를 얹는다.
            var dim = MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Soot, 0.35f), null, true);
            zeroTop = PrimitiveFactory.Quad(top.transform, "ZeroTop", Vector2.one, dim, new Vector3(0f, 0f, -0.002f));
            zeroFront = PrimitiveFactory.Quad(front.transform, "ZeroFront", Vector2.one, dim, new Vector3(0f, 0f, -0.002f));
            zeroTop.SetActive(false);
            zeroFront.SetActive(false);

            topText = MakeNumber("TopNumber", new Vector3(0f, Size * 0.5f + 0.006f, 0f), Quaternion.Euler(90f, 0f, 0f));
            frontText = MakeNumber("FrontNumber", new Vector3(0f, 0f, -Size * 0.5f - 0.006f), Quaternion.identity);

            ShowUnknown();
        }

        private BigNumberText MakeNumber(string name, Vector3 localPosition, Quaternion localRotation)
        {
            var tmp = PrimitiveFactory.Text(transform, name, "?", 4f, ArtPalette.Ink, localPosition, true);
            tmp.transform.localRotation = localRotation;
            return tmp.gameObject.AddComponent<BigNumberText>();
        }

        /// <summary>아직 굴리지 않은 상태(물음표).</summary>
        public void ShowUnknown()
        {
            HasValue = false;
            zeroTop.SetActive(false);
            zeroFront.SetActive(false);
            foreach (var text in new[] { topText, frontText })
            {
                text.Label.fontSize = TextFaceHeight * DiceFaceSizing.OneOrTwoCharRatio;
                text.Label.color = ArtPalette.BoneDim;
                text.Label.text = "?";
            }
        }

        /// <summary>값을 그대로 표시한다. faces는 이 주사위의 현재 여섯 면(최댓값 강조 판단용, 없으면 강조 안 함).</summary>
        public void ShowValue(BigInteger value, IReadOnlyList<BigInteger> faces)
        {
            HasValue = true;
            Value = value;
            var isZero = value.IsZero;
            var isMax = IsUniqueMaxHighlight(value, faces);
            Color color = isZero ? ArtPalette.Blood : (isMax ? ArtPalette.CandleDeep : ArtPalette.Ink);

            zeroTop.SetActive(isZero);
            zeroFront.SetActive(isZero);
            topText.Show(value, TextFaceHeight, color);
            frontText.Show(value, TextFaceHeight, color);
        }

        private static bool IsUniqueMaxHighlight(BigInteger value, IReadOnlyList<BigInteger> faces)
        {
            if (faces == null || faces.Count == 0) return false;
            var max = faces[0];
            var min = faces[0];
            foreach (var face in faces)
            {
                if (face > max) max = face;
                if (face < min) min = face;
            }

            return max != min && value == max;
        }

        /// <summary>마지막으로 표시한 값이 너무 작아 보조 표시(툴팁 등)가 필요한지.</summary>
        public bool NeedsAssistiveDisplay => HasValue && DiceFaceSizing.NeedsAssistiveDisplay(Value);

        /// <summary>
        /// 굴림 연출: 위로 튀며 한 바퀴 구르고(면이 빠르게 바뀜), 최종 값으로 멈춘 뒤 살짝 눌렸다 돌아온다.
        /// 한 주사위 0.15~0.25초(ART_BIBLE §6.3). 코루틴으로 실행하고 끝나면 값이 확정되어 있다.
        /// </summary>
        public IEnumerator Roll(BigInteger finalValue, IReadOnlyList<BigInteger> faces, float duration = 0.22f)
        {
            var lastIndex = -1;
            yield return Tween.Run(duration, Ease.Linear, t =>
            {
                transform.localPosition = restPosition + new Vector3(0f, Mathf.Sin(t * Mathf.PI) * 0.45f, 0f);
                transform.localRotation = Quaternion.Euler(t * 360f, 0f, 0f);
                var index = (int)(t * duration * 20f);
                if (index != lastIndex && faces != null && faces.Count > 0)
                {
                    lastIndex = index;
                    ShowValue(faces[index % faces.Count], faces);
                }
            });

            transform.localPosition = restPosition;
            transform.localRotation = Quaternion.identity;
            ShowValue(finalValue, faces);

            yield return Tween.Run(0.12f, Ease.OutCubic, t => transform.localScale = Vector3.one * (1.12f - 0.12f * t));
        }

        /// <summary>최솟값 재굴림 신호(§6.3): 숫자가 Blood로 두 번 깜빡인다.</summary>
        public IEnumerator FlashMinimum()
        {
            for (var i = 0; i < 2; i++)
            {
                SetNumberColor(ArtPalette.Blood);
                yield return new WaitForSecondsRealtime(0.08f);
                SetNumberColor(ArtPalette.Ink);
                yield return new WaitForSecondsRealtime(0.08f);
            }
        }

        /// <summary>카드 효과로 값이 바뀔 때 크게 한 번 튀는 표시(값 갱신은 호출 쪽이 ShowValue로).</summary>
        public IEnumerator Pulse()
        {
            yield return Tween.Run(0.18f, Ease.OutCubic, t => transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(t * Mathf.PI)));
            transform.localScale = Vector3.one;
        }

        private void SetNumberColor(Color color)
        {
            if (topText != null) topText.Label.color = color;
            if (frontText != null) frontText.Label.color = color;
        }
    }
}
