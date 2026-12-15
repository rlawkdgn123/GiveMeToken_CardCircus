using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// 임시 아트 팔레트(ART_BIBLE §3.1). 색은 모두 여기 한 곳에서만 정한다.
    /// 값을 바꿀 때는 ART_BIBLE 표와 같이 고친다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ArtPalette
    {
        // 텍스처 원색 보존용 곱셈 항등값. 단색 표면에는 쓰지 않는다.
        public static readonly Color32 TextureTint = new Color32(255, 255, 255, 255);
        public static readonly Color32 Void = new Color32(0x12, 0x0B, 0x0C, 0xFF);
        public static readonly Color32 Soot = new Color32(0x24, 0x17, 0x16, 0xFF);
        public static readonly Color32 Rail = new Color32(0x3A, 0x24, 0x18, 0xFF);
        public static readonly Color32 Felt = new Color32(0x5A, 0x1F, 0x26, 0xFF);
        public static readonly Color32 FeltDeep = new Color32(0x3E, 0x15, 0x1B, 0xFF);
        public static readonly Color32 Stripe = new Color32(0x9C, 0x2F, 0x2C, 0xFF);
        public static readonly Color32 Mustard = new Color32(0xB5, 0x8E, 0x3A, 0xFF);
        public static readonly Color32 Teal = new Color32(0x3F, 0x6B, 0x66, 0xFF);
        public static readonly Color32 Bone = new Color32(0xE3, 0xD3, 0xB0, 0xFF);
        public static readonly Color32 BoneDim = new Color32(0xB8, 0xA8, 0x8A, 0xFF);
        public static readonly Color32 Ink = new Color32(0x1B, 0x12, 0x10, 0xFF);
        public static readonly Color32 Blood = new Color32(0x8E, 0x1F, 0x1F, 0xFF);
        public static readonly Color32 Candle = new Color32(0xF2, 0xA3, 0x3C, 0xFF);
        /// <summary>밝은 바탕 위에서 읽히는 어두운 호박색. 주사위 최댓값 숫자 등 Bone 바탕 위 강조에 쓴다(Candle은 어두운 바탕용).</summary>
        public static readonly Color32 CandleDeep = new Color32(0xB3, 0x59, 0x0E, 0xFF);

        /// <summary>노드 종류 색(§3.1): 일반 전투 Mustard, 이벤트 Teal, 엘리트 Stripe, 보스 Blood.</summary>
        public static Color32 ForNodeKind(NodeKind kind)
        {
            switch (kind)
            {
                case NodeKind.Event: return Teal;
                case NodeKind.Elite: return Stripe;
                case NodeKind.Boss: return Blood;
                default: return Mustard;
            }
        }

        /// <summary>어둡게(amount 0~1). 비활성·사용한 카드 표시에 쓴다.</summary>
        public static Color32 Darken(Color32 color, float amount)
        {
            var k = 1f - Mathf.Clamp01(amount);
            return new Color32((byte)(color.r * k), (byte)(color.g * k), (byte)(color.b * k), color.a);
        }

        public static Color32 WithAlpha(Color32 color, float alpha) =>
            new Color32(color.r, color.g, color.b, (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));
    }

    /// <summary>화면 표시용 노드 종류. 규칙 코어의 종류와 분리해 둔다(화면 코드가 규칙을 계산하지 않음).</summary>
    public enum NodeKind
    {
        Battle,
        Event,
        Elite,
        Boss
    }
}
