using System;

namespace Game.Presentation.Battle
{
    /// <summary>손패 카드 한 장의 자리(손패 루트 기준 로컬 좌표, 화면 평행 면 위).</summary>
    public readonly struct HandSlotPose
    {
        public float X { get; }
        public float Y { get; }
        /// <summary>화면을 보는 방향 축으로의 회전(도). 부채꼴로 기울어지는 각.</summary>
        public float RollDegrees { get; }

        public HandSlotPose(float x, float y, float rollDegrees)
        {
            X = x;
            Y = y;
            RollDegrees = rollDegrees;
        }
    }

    /// <summary>
    /// 손패 부채꼴 배치 계산(순수 함수, Unity 비의존). 카드가 많아지면 간격이 줄어 겹치고,
    /// 양 끝이 아래로 처지며 살짝 기운다. 값은 BattleLayout/BattleScreen에서 조정한다.
    /// </summary>
    public static class HandFanLayout
    {
        public static HandSlotPose[] Compute(int count, float zoneWidth, float cardWidth, float maxSpacing,
            float arcDrop = 0.18f, float maxRollDegrees = 5f)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            var poses = new HandSlotPose[count];
            if (count == 0) return poses;

            var spacing = count == 1
                ? 0f
                : Math.Min(maxSpacing, Math.Max(0f, (zoneWidth - cardWidth) / (count - 1)));
            var half = (count - 1) * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var offset = i - half;
                var t = half <= 0f ? 0f : offset / half; // -1 ~ 1
                poses[i] = new HandSlotPose(offset * spacing, -arcDrop * t * t, -maxRollDegrees * t);
            }

            return poses;
        }
    }
}
