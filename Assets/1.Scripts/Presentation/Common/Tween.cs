using System;
using System.Collections;
using UnityEngine;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 코루틴 기반의 단순 트윈. 연출 순서(BattleSequencer 등)는 이 위에서 yield로 이어 붙인다.
    /// 반응 연출은 슬롯 부모의 트랜스폼·틴트에만 건다(A-1).
    /// </summary>
    public static class Tween
    {
        /// <summary>duration 초 동안 0→1로 진행하며 apply를 부른다. 끝에서 apply(1)을 한 번 보장한다.</summary>
        public static IEnumerator Run(float duration, Func<float, float> ease, Action<float> apply)
        {
            if (apply == null) throw new ArgumentNullException(nameof(apply));
            ease = ease ?? Ease.Linear;
            if (duration <= 0f)
            {
                apply(ease(1f));
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < duration)
            {
                apply(ease(elapsed / duration));
                yield return null;
                if (!SettingsOverlay.Blocked) elapsed += Time.unscaledDeltaTime;
            }

            apply(ease(1f));
        }

        public static IEnumerator Move(Transform target, Vector3 to, float duration, Func<float, float> ease = null)
        {
            var from = target.position;
            return Run(duration, ease, t => { if (target != null) target.position = Vector3.LerpUnclamped(from, to, t); });
        }

        public static IEnumerator MoveLocal(Transform target, Vector3 to, float duration, Func<float, float> ease = null)
        {
            var from = target.localPosition;
            return Run(duration, ease, t => { if (target != null) target.localPosition = Vector3.LerpUnclamped(from, to, t); });
        }

        public static IEnumerator Scale(Transform target, Vector3 to, float duration, Func<float, float> ease = null)
        {
            var from = target.localScale;
            return Run(duration, ease, t => { if (target != null) target.localScale = Vector3.LerpUnclamped(from, to, t); });
        }

        public static IEnumerator Rotate(Transform target, Quaternion to, float duration, Func<float, float> ease = null)
        {
            var from = target.rotation;
            return Run(duration, ease, t => { if (target != null) target.rotation = Quaternion.SlerpUnclamped(from, to, t); });
        }

        /// <summary>감쇠하는 좌우 흔들림(피격·거부 표현). 끝에서 원래 위치로 돌아온다.</summary>
        public static IEnumerator Shake(Transform target, float amplitude, float duration, int cycles = 4)
        {
            var origin = target.localPosition;
            yield return Run(duration, Ease.Linear, t =>
            {
                if (target == null) return;
                var damp = 1f - t;
                var offset = Mathf.Sin(t * cycles * Mathf.PI * 2f) * amplitude * damp;
                target.localPosition = origin + new Vector3(offset, 0f, 0f);
            });
            if (target != null) target.localPosition = origin;
        }
    }
}
