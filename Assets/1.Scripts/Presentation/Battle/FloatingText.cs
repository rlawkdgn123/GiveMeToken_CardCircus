using System.Collections;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>증감 숫자(−3, +12 등)가 위로 떠오르며 사라지는 짧은 표시. 숫자는 호출하는 쪽이 코어 값을 문자열로 넘긴다.</summary>
    public static class FloatingText
    {
        public static void Spawn(MonoBehaviour host, Transform parent, string text, Color color, Vector3 worldPosition,
            float cameraPitchDegrees, float fontSize = 4f, float duration = 0.9f)
        {
            var tmp = PrimitiveFactory.Text(parent, "Float", text, fontSize, color, Vector3.zero, true);
            tmp.transform.position = worldPosition;
            tmp.transform.rotation = Quaternion.Euler(cameraPitchDegrees, 0f, 0f);
            host.StartCoroutine(Rise(tmp, duration));
        }

        private static IEnumerator Rise(TMPro.TextMeshPro tmp, float duration)
        {
            var start = tmp.transform.position;
            var up = tmp.transform.up * 0.8f;
            var color = tmp.color;
            yield return Tween.Run(duration, Ease.OutCubic, t =>
            {
                if (tmp == null) return;
                tmp.transform.position = start + up * t;
                tmp.color = new Color(color.r, color.g, color.b, t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f);
            });
            if (tmp != null) Object.Destroy(tmp.gameObject);
        }
    }
}
