using System;
using Game.Core.Shop;
using Game.Presentation.Common;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 노점의 순수 배치·표시 규칙(ART_BIBLE §6.6). Unity 오브젝트를 만들지 않아 EditMode로 검증할 수 있다.
    /// 좌표는 월드: 테이블 평면은 XZ(전투와 같은 16 × 9), 플레이어(카메라) 쪽이 -Z, 먼 쪽이 +Z.
    /// 2D 성격의 띠(미리보기·확대 카드·확인 모달)는 카메라 앞 공중의 화면 평행 보드 로컬 좌표(+y 위, -z가 보는 쪽)를 쓴다.
    /// 규칙(가격·유효성)은 계산하지 않는다. 여기서는 위치·글자·등급 표시만 정한다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ShopLayout
    {
        public const int DiceSlotCount = 6;
        public const int CardSlotCount = 4;
        public const int TotalSlotCount = DiceSlotCount + CardSlotCount;

        // 테이블 크기는 전투와 같다(BattleLayout.TableWidth/TableDepth).
        public const float TableWidth = 16f;
        public const float TableDepth = 9f;

        // 앞쪽 레일·좌우 가장자리의 팻말까지 보이는 내려다보기 구도.
        public const float CameraPitch = 70f;
        public const float CameraDistance = 16.3f;
        public static readonly Vector3 CameraTarget = new Vector3(0f, 0.3f, 0f);
        public const float CardWidth = 1.65f;
        public const float CardHeight = CardWidth * 7f / 5f;
        public const int DiceColumns = 3;
        public const int CardColumns = 2;
        public const float DiceSlotPitch = 2.05f;
        public const float CardSlotPitch = 2.15f;
        public const float SlotPitch = DiceSlotPitch;
        public const float RowPitch = 3.13f;
        public const float StandLean = CameraPitch;
        public const float DiceShelfTop = 0.14f;
        public const float CardShelfTop = DiceShelfTop;
        public const float DiceFootZ = 0.87f;
        public const float CardFootZ = DiceFootZ;
        public const float DiceCenter = -3.10f;
        public const float CardCenter = 2.29f;
        public const float PriceFrontOffset = 0.32f;
        public const float PriceTilt = 85f;
        public const float PriceDiameter = 0.6f;

        public static readonly Vector3 LeverFoot = new Vector3(-7.0f, 0.38f, 1.5f);
        public static readonly Vector3 LeverPlateFoot = new Vector3(-7.02f, 0f, 0.72f);
        public static readonly Vector3 ExitFoot = new Vector3(6.15f, 0f, -3.45f);
        public static readonly Vector2 ExitSignSize = new Vector2(1.9f, 0.6f);
        public static readonly Vector2 HealthSpot = new Vector2(-6.28f, -3.85f);
        public static readonly Vector3 DiceRowSignFoot = new Vector3(DiceCenter, 0.19f, 3.45f);
        public static readonly Vector3 CardRowSignFoot = new Vector3(CardCenter, 0.19f, 3.45f);
        public static readonly Vector2 RowSignSize = new Vector2(1.7f, 0.49f);
        // 오른쪽 열은 카드 파쇄기 두 대(제거·리롤)와 나가기, 왼쪽 열은 주사위 리롤 레버와 내 덱·체력. 이름 명판은 각 사물 바로 앞에 눕힌다.
        public static readonly Vector3 RemoveFoot = new Vector3(6.15f, 0f, 2.1f);
        public static readonly Vector3 CardRerollFoot = new Vector3(6.15f, 0f, -0.85f);
        public static readonly Vector3 DeckFoot = new Vector3(-7.05f, 0f, -1.3f);
        public static readonly Vector3 ShredderPlateOffset = new Vector3(0f, 0f, -1.12f);
        public static readonly Vector3 DeckPlateOffset = new Vector3(0f, 0f, -1.22f);
        public static readonly Vector2 NameplateSize = new Vector2(1.72f, 0.42f);
        public const float NameplateCoin = 0.5f;

        // 화면 평행 보드(카메라 앞 공중) 로컬 좌표.
        // 화면 평행 보드는 테이블 천 아래로 파묻히지 않게 카메라 가까이(거리 9)에 두고, 화면에서 같은 크기로 보이도록
        // 기준 거리(14.5)에 대한 비율만큼 축소한다. 보드 로컬 좌표(위 상수)는 기준 거리 화면에서의 값이다.
        public const float BoardReferenceDistance = 14.5f;
        public const float BoardDistance = 9f;
        public const float BoardScale = BoardDistance / BoardReferenceDistance;
        public static readonly Vector2 PreviewCenter = new Vector2(0f, -3.57f);
        public static readonly Vector2 PreviewSize = new Vector2(10.2f, 1.4f);
        public static readonly Vector2 EnlargedCardCenter = new Vector2(-3.25f, 0.4f);
        public const float EnlargedCardWidth = 2.0f;
        public static readonly Vector2 BoardToastCenter = PreviewCenter;
        public static readonly Vector2 BoardWarnCenter = new Vector2(0f, -2.72f);

        // 한쪽씩 두 줄, 왼쪽 위부터 행 우선. 반환하는 점은 눕힌 상품 아래쪽 모서리의 중앙이다.
        public static Vector2 DiceSlotCenter(int index)
        {
            if (index < 0 || index >= DiceSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return new Vector2(DiceCenter + (index % DiceColumns - 1) * DiceSlotPitch, DiceFootZ - index / DiceColumns * RowPitch);
        }

        public static Vector2 CardSlotCenter(int index)
        {
            if (index < 0 || index >= CardSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return new Vector2(CardCenter + (index % CardColumns - 0.5f) * CardSlotPitch, CardFootZ - index / CardColumns * RowPitch);
        }

        /// <summary>10칸 통합 번호(0~5 주사위, 6~9 카드).</summary>
        public static Vector2 SlotCenter(int flatIndex) =>
            flatIndex < DiceSlotCount ? DiceSlotCenter(flatIndex) : CardSlotCenter(flatIndex - DiceSlotCount);

        /// <summary>칸 번호 → 선반 상면 높이.</summary>
        public static float SlotShelfTop(int flatIndex) => flatIndex < DiceSlotCount ? DiceShelfTop : CardShelfTop;

        /// <summary>월드 점이 카메라 앞으로 떨어진 거리(카메라 forward 축 성분). 카메라는 target 뒤·위에서 pitch만큼 내려다본다.</summary>
        public static float ForwardDepth(Vector3 world)
        {
            var d = world - CameraTarget;
            var pitch = CameraPitch * Mathf.Deg2Rad;
            return CameraDistance + (-d.y * Mathf.Sin(pitch) + d.z * Mathf.Cos(pitch));
        }

        /// <summary>깊이 depth에서 월드 가로 폭 width가 차지하는 화면 가로 비율(0~1). FOV는 세로 35, 화면비 기본 16:9.</summary>
        public static float ScreenWidthFraction(float width, float depth, float aspect = 16f / 9f)
        {
            var visible = 2f * depth * Mathf.Tan(CameraPose.DefaultFov * 0.5f * Mathf.Deg2Rad) * aspect;
            return width / visible;
        }

        /// <summary>카메라 투영 기준으로 가로가 화면 가장자리 5 % 여유 안에 들어오는지(월드 폭이 아니라 화면 폭 기준).</summary>
        public static bool InsideSafeArea(float centerX, float width, float depth, float aspect = 16f / 9f)
        {
            var half = ScreenWidthFraction(width, depth, aspect) * 0.5f;
            var center = ScreenWidthFraction(centerX, depth, aspect);
            return Mathf.Abs(center) + half <= 0.5f * 0.95f;
        }

        /// <summary>왼쪽 개조 진열대 한 줄의 화면 가로 비율.</summary>
        public static float DiceRowScreenFraction()
        {
            var width = (DiceColumns - 1) * DiceSlotPitch + CardWidth;
            var middle = new Vector3(DiceCenter, DiceShelfTop, DiceFootZ + CardHeight * 0.5f);
            return ScreenWidthFraction(width, ForwardDepth(middle));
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
