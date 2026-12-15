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
    /// 판독이 쉬운 앞면과 윗면에 같은 결과를 표시하고 회전 중 다른 면에도 실제 눈을 표시한다.
    /// 0은 Blood 숫자 + 어두운 바탕, 그 주사위의 최댓값 면은 어두운 호박색 숫자. 규칙은 계산하지 않는다.
    /// </summary>
    public sealed class DieView : MonoBehaviour
    {
        public const float Size = 0.675f; // 카드 폭의 약 0.45배

        private const float FaceInset = 0.86f;
        private const float TextFaceHeight = Size * 10f * FaceInset; // TMP 글꼴 크기 단위(월드 높이 × 10)

        private readonly GameObject[] dim = new GameObject[6];
        private readonly BigNumberText[] numbers = new BigNumberText[6];
        private TextMeshPro detail;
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

        internal void SetRestPosition(Vector3 position)
        {
            restPosition = position;
            transform.localPosition = position;
        }

        private void Build(ArtSlotCatalog catalog)
        {
            restPosition = transform.localPosition;

            var body = ArtResolver.CreateSlot(transform, ArtSlotKeys.DiceBody, catalog);
            body.transform.localScale = Vector3.one * Size;

            var rotations = new[] { Quaternion.Euler(90f, 0f, 0f), Quaternion.identity,
                Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(0f, -90f, 0f),
                Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(-90f, 0f, 0f) };
            for (var i = 0; i < rotations.Length; i++)
            {
                var anchor = PrimitiveFactory.Empty(transform, $"Side{i}").transform;
                anchor.localRotation = rotations[i];
                anchor.localPosition = rotations[i] * Vector3.back * (Size * 0.5f + 0.001f);
                var face = ArtResolver.CreateSlot(anchor, ArtSlotKeys.DiceFace, catalog);
                face.transform.localScale = new Vector3(Size * FaceInset, Size * FaceInset, 1f);
                dim[i] = PrimitiveFactory.Quad(anchor, "Zero", Vector2.one * (Size * FaceInset),
                    MaterialLibrary.Unlit(ArtPalette.BoneDim), Vector3.back * 0.001f);
                var tmp = PrimitiveFactory.Text(anchor, "Number", "?", 4f, ArtPalette.Ink, Vector3.back * 0.003f, true);
                numbers[i] = tmp.gameObject.AddComponent<BigNumberText>();
            }
            detail = PrimitiveFactory.Text(transform, "FullValue", "", 2f, ArtPalette.Bone,
                new Vector3(0f, Size * 1.33f, 0f), true);
            detail.transform.localRotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            ShowUnknown();
        }

        private void Unknown(int index)
        {
            dim[index].SetActive(false);
            var label = numbers[index].Label;
            label.fontSize = TextFaceHeight * DiceFaceSizing.OneOrTwoCharRatio;
            label.color = ArtPalette.BoneDim;
            label.text = "?";
        }

        public void ShowUnknown()
        {
            HasValue = false;
            for (var i = 0; i < numbers.Length; i++) Unknown(i);
            detail.gameObject.SetActive(false);
        }

        public void ShowValue(BigInteger value, IReadOnlyList<BigInteger> faces)
        {
            HasValue = true;
            Value = value;
            var first = 0;
            if (faces != null)
                for (var i = 0; i < faces.Count; i++)
                    if (faces[i] == value) { first = i; break; }

            for (var side = 0; side < numbers.Length; side++)
            {
                if (side > 1 && (faces == null || side >= faces.Count)) { Unknown(side); continue; }
                var face = side <= 1 ? value : faces[(first + side) % faces.Count];
                dim[side].SetActive(face.IsZero);
                var color = face.IsZero ? ArtPalette.Blood :
                    IsUniqueMaxHighlight(face, faces) ? ArtPalette.CandleDeep : ArtPalette.Ink;
                numbers[side].Show(face, TextFaceHeight, color, maxWidth: Size * FaceInset * 0.94f);
            }
            detail.gameObject.SetActive(NeedsAssistiveDisplay);
            if (NeedsAssistiveDisplay)
            {
                detail.text = BigNumberFormat.ToText(value);
                detail.fontSize = 2f;
                var width = detail.GetPreferredValues(detail.text).x;
                if (width > 1.7f) detail.fontSize *= 1.7f / width;
            }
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
        public bool NeedsAssistiveDisplay => HasValue && numbers[0].NeedsAssistiveDisplay;

        /// <summary>
        /// 굴림 연출: 위로 튀며 한 바퀴 구르고(면이 빠르게 바뀜), 최종 값으로 멈춘다.
        /// 한 주사위 0.15~0.25초(ART_BIBLE §6.3). 코루틴으로 실행하고 끝나면 값이 확정되어 있다.
        /// </summary>
        public IEnumerator Roll(BigInteger finalValue, IReadOnlyList<BigInteger> faces, float duration = 0.22f)
        {
            var lastIndex = -1;
            var fadePrevious = HasValue && faces != null && faces.Count > 0;
            detail.gameObject.SetActive(false);
            yield return Tween.Run(duration, Ease.Linear, t =>
            {
                transform.localPosition = restPosition + new Vector3(0f, Mathf.Sin(t * Mathf.PI) * 0.45f, 0f);
                transform.localRotation = Quaternion.Euler(t * 360f, 0f, 0f);
                // 기존 굴림 시간 안에서 직전 결과를 흐린 뒤 실제 면을 차례로 보인다.
                const float fadeEnd = 0.2f;
                if (fadePrevious && t < fadeEnd)
                {
                    foreach (var number in numbers) number.Label.alpha = 1f - t / fadeEnd;
                    return;
                }
                var index = (int)(t * duration * 20f);
                if (index != lastIndex && faces != null && faces.Count > 0)
                {
                    lastIndex = index;
                    ShowValue(faces[index % faces.Count], faces);
                    detail.gameObject.SetActive(false);
                }
            });

            transform.localPosition = restPosition;
            transform.localRotation = Quaternion.identity;
            ShowValue(finalValue, faces);
        }

        public IEnumerator FlashMinimum()
        {
            var label = numbers[0].Label;
            var previous = label.color;
            label.color = ArtPalette.Blood;
            numbers[1].Label.color = ArtPalette.Blood;
            label.transform.localScale = Vector3.one * 1.15f;
            yield return new WaitForSecondsRealtime(0.07f);
            label.transform.localScale = Vector3.one;
            label.color = previous;
            numbers[1].Label.color = previous;
        }

        /// <summary>카드 효과로 값이 바뀔 때 크게 한 번 튀는 표시(값 갱신은 호출 쪽이 ShowValue로).</summary>
        public IEnumerator Pulse()
        {
            yield return Tween.Run(0.18f, Ease.OutCubic, t => transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(t * Mathf.PI)));
            transform.localScale = Vector3.one;
        }
    }
}
