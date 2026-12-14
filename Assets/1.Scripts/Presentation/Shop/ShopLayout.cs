using System;
using Game.Core.Shop;
using Game.Presentation.Common;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 진열대의 순수 배치·표시 규칙(ART_BIBLE §6.6). Unity 오브젝트를 만들지 않아 EditMode로 검증할 수 있다.
    /// 좌표는 보드 로컬: 가로 16 × 세로 9, 원점 중앙, +y 위. 보드는 카메라를 마주 보게 기울여 세운다.
    /// 규칙(가격·유효성)은 계산하지 않는다. 여기서는 위치·글자·등급 표시만 정한다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ShopLayout
    {
        public const int DiceSlotCount = 6;
        public const int CardSlotCount = 3;
        public const int TotalSlotCount = DiceSlotCount + CardSlotCount;

        public const float BoardWidth = 16f;
        public const float BoardHeight = 9f;

        public const float CardWidth = 1.5f;
        public const float CardHeight = CardWidth * 7f / 5f;
        public const float SlotPitch = 1.8f;

        public const float DiceRowY = 1.05f;
        public const float CardRowY = -1.75f;
        public const float PriceTagOffsetY = -(CardHeight * 0.5f + 0.3f);

        public static readonly Vector2 CanopyCenter = new Vector2(0f, 4.1f);
        public static readonly Vector2 CanopySize = new Vector2(BoardWidth, 0.8f);
        public static readonly Vector2 PreviewCenter = new Vector2(0f, 3.0f);
        public static readonly Vector2 PreviewSize = new Vector2(12.6f, 1.4f);
        public static readonly Vector2 EnlargedCardCenter = new Vector2(6.5f, 1.4f);
        public const float EnlargedCardWidth = 2.2f;
        public static readonly Vector2 DiceRowSignCenter = new Vector2(-6.5f, DiceRowY);
        public static readonly Vector2 CardRowSignCenter = new Vector2(-6.5f, CardRowY);
        public static readonly Vector2 RowSignSize = new Vector2(1.3f, 0.55f);
        public static readonly Vector2 LeverCenter = new Vector2(6.6f, -1.9f);
        public static readonly Vector2 ExitCenter = new Vector2(-6.4f, -3.95f);
        public static readonly Vector2 HealthCenter = new Vector2(-3.0f, -3.95f);

        /// <summary>가로 방향 칸 번호 → 중심. 윗줄 6칸은 폭 전체에 균등, 아랫줄 3칸은 가운데 정렬.</summary>
        public static Vector2 DiceSlotCenter(int index)
        {
            if (index < 0 || index >= DiceSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return new Vector2((index - (DiceSlotCount - 1) * 0.5f) * SlotPitch, DiceRowY);
        }

        public static Vector2 CardSlotCenter(int index)
        {
            if (index < 0 || index >= CardSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return new Vector2((index - (CardSlotCount - 1) * 0.5f) * SlotPitch, CardRowY);
        }

        /// <summary>9칸 통합 번호(0~5 주사위, 6~8 카드).</summary>
        public static Vector2 SlotCenter(int flatIndex) =>
            flatIndex < DiceSlotCount ? DiceSlotCenter(flatIndex) : CardSlotCenter(flatIndex - DiceSlotCount);

        /// <summary>세이프 영역(가장자리 5 % 안쪽) 안에 있는지.</summary>
        public static bool InsideSafeArea(Vector2 center, Vector2 size)
        {
            float halfW = BoardWidth * 0.5f * 0.95f;
            float halfH = BoardHeight * 0.5f * 0.95f;
            return center.x - size.x * 0.5f >= -halfW && center.x + size.x * 0.5f <= halfW
                && center.y - size.y * 0.5f >= -halfH && center.y + size.y * 0.5f <= halfH;
        }

        /// <summary>
        /// 주사위 상품 카드 하단 줄: 대상 주사위 표기. 지정 칸은 「N번 주사위」, 직접 선택 칸은 「선택」.
        /// assignedTargetIndex는 Core의 0부터 시작하는 번호.
        /// </summary>
        public static string TargetLabel(int? assignedTargetIndex) =>
            assignedTargetIndex.HasValue ? $"{assignedTargetIndex.Value + 1}번 주사위" : "선택";

        /// <summary>가격표 문자열. 값을 그대로 쓰고 축약하지 않는다. 가격을 알 수 없으면 줄표.</summary>
        public static string PriceText(BigInteger? price) =>
            price.HasValue ? BigNumberFormat.ToText(price.Value) : "-";

        public static string RerollCostText(BigInteger? cost) => PriceText(cost);

        /// <summary>등급 표식 글자(C/B/A/S/특수). 색은 GradeColor.</summary>
        public static string GradeLetter(ShopTier tier)
        {
            switch (tier)
            {
                case ShopTier.Low: return "C";
                case ShopTier.Medium: return "B";
                case ShopTier.High: return "A";
                case ShopTier.Rare: return "S";
                default: return "특수";
            }
        }

        /// <summary>등급 색(§6.6): C=Bone, B=Mustard, A=Stripe, S=Candle, 특수=Teal.</summary>
        public static Color32 GradeColor(ShopTier tier)
        {
            switch (tier)
            {
                case ShopTier.Low: return Art.ArtPalette.Bone;
                case ShopTier.Medium: return Art.ArtPalette.Mustard;
                case ShopTier.High: return Art.ArtPalette.Stripe;
                case ShopTier.Rare: return Art.ArtPalette.Candle;
                default: return Art.ArtPalette.Teal;
            }
        }
    }
}
