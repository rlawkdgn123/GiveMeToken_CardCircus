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
    /// 좌표는 월드: 테이블 평면은 XZ(전투와 같은 16 × 9), 플레이어(카메라) 쪽이 -Z, 뒤쪽 선반이 +Z.
    /// 2D 성격의 띠(미리보기·확대 카드·확인 모달)는 카메라 앞 공중의 화면 평행 보드 로컬 좌표(+y 위, -z가 보는 쪽)를 쓴다.
    /// 규칙(가격·유효성)은 계산하지 않는다. 여기서는 위치·글자·등급 표시만 정한다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ShopLayout
    {
        public const int DiceSlotCount = 6;
        public const int CardSlotCount = 3;
        public const int TotalSlotCount = DiceSlotCount + CardSlotCount;

        // 테이블 크기는 전투와 같다(BattleLayout.TableWidth/TableDepth).
        public const float TableWidth = 16f;
        public const float TableDepth = 9f;

        // 카메라(T16 40~50 안): 바라볼 점 + 거리 + pitch. FOV는 CameraPose.DefaultFov(35).
        public const float CameraPitch = 45f;
        public const float CameraDistance = 15.5f;
        public static readonly Vector3 CameraTarget = new Vector3(0f, 1.5f, 1f);

        public const float CardWidth = 1.65f;
        public const float CardHeight = CardWidth * 7f / 5f;
        /// <summary>윗단 6칸 간격: 화면 가로 약 70 %(ART_BIBLE)를 채우도록 넓힌다. 아랫단 3칸은 따로 둔다.</summary>
        public const float DiceSlotPitch = 2.3f;
        public const float CardSlotPitch = 1.8f;
        public const float SlotPitch = DiceSlotPitch;
        /// <summary>간판은 발밑 피벗에서 카메라 pitch의 절반만 뒤로 기울인다(적 스탠디와 같은 규칙).</summary>
        public const float StandLean = CameraPitch * 0.5f;

        // 계단식 선반 두 단: 뒤·위 단은 주사위 6칸, 앞·아래 단은 카드 3칸. 앞단 카드가 윗줄을 가리지 않도록 앞단 발밑을 앞쪽(z 0.8)에 둔다.
        public const float DiceShelfTop = 1.2f;
        public const float CardShelfTop = 0.4f;
        public const float DiceFootZ = 3.0f;
        public const float CardFootZ = -0.6f;
        public const float DiceShelfFrontZ = 2.45f;
        public const float CardShelfFrontZ = -1.05f;
        // 뒷벽은 먼 레일(z 4.5~5.0) 안쪽 z 3.95~4.45에 둬 레일과 겹치지 않게 한다. 윗단 선반 뒤 끝도 같은 면.
        public const float WallFrontZ = 3.95f;
        public const float WallThickness = 0.5f;
        public const float WallHeight = 3.9f;
        public const float DiceShelfHalfWidth = 7.8f;
        public const float CardShelfHalfWidth = 5.0f;

        /// <summary>가격 원: 선반 앞 모서리에 눕혀(65도) 붙인다. 발밑에서 앞으로 떨어진 거리.</summary>
        public const float PriceFrontOffset = 0.3f;
        public const float PriceTilt = 65f;
        public const float PriceDiameter = 0.6f;

        // 테이블 위 사물(발밑 월드 좌표). 레버는 오른쪽 위(뒤쪽), 나가기 팻말은 왼쪽 앞. 체력 간판은 BattleLayout.HealthMeterSpot.
        public static readonly Vector3 LeverFoot = new Vector3(7.3f, 0f, 1.4f);
        public static readonly Vector3 LeverCostFoot = new Vector3(7.3f, 0.02f, 0.45f);
        public static readonly Vector3 ExitFoot = new Vector3(-5.6f, 0f, -2.6f);
        /// <summary>상점의 체력 간판 자리(XZ). 전투 자리(BattleLayout.HealthMeterSpot)가 바뀌어도 앞단 선반(x ±4.8)과 겹치지 않게 따로 둔다.</summary>
        public static readonly Vector2 HealthSpot = new Vector2(-6.8f, -0.3f);
        public static readonly Vector3 DiceRowSignFoot = new Vector3(-7.4f, DiceShelfTop, DiceFootZ);
        public static readonly Vector3 CardRowSignFoot = new Vector3(-4.0f, CardShelfTop, CardFootZ);
        public static readonly Vector2 RowSignSize = new Vector2(0.8f, 0.45f);
        /// <summary>덱 보기 팻말: 테이블 앞 왼쪽 바닥(기둥 + 기울인 판). 나가기 팻말·미리보기 띠 왼쪽 끝과 겹치지 않는다.</summary>
        public static readonly Vector3 DeckSignFoot = new Vector3(-3.9f, 0f, -1.45f);
        public static readonly Vector2 DeckSignSize = new Vector2(1.1f, 0.55f);
        /// <summary>카드 제거 서비스 칸(고정 1칸): 아랫단 카드 선반을 오른쪽으로 연장한 자리. 리롤 대상이 아니다.</summary>
        public static readonly Vector3 RemoveSlotFoot = new Vector3(3.9f, CardShelfTop, CardFootZ);

        // 화면 평행 보드(카메라 앞 공중) 로컬 좌표.
        // 화면 평행 보드는 테이블 천 아래로 파묻히지 않게 카메라 가까이(거리 9)에 두고, 화면에서 같은 크기로 보이도록
        // 기준 거리(14.5)에 대한 비율만큼 축소한다. 보드 로컬 좌표(위 상수)는 기준 거리 화면에서의 값이다.
        public const float BoardReferenceDistance = 14.5f;
        public const float BoardDistance = 9f;
        public const float BoardScale = BoardDistance / BoardReferenceDistance;
        // 캡처 검토: 윗단 개조 이름을 가리지 않게 미리보기 띠를 아래(빈 테이블 앞쪽)로 내렸다. 체력 간판·나가기·레버 명판과 안 겹치는 폭.
        public static readonly Vector2 PreviewCenter = new Vector2(0.4f, -3.35f);
        public static readonly Vector2 PreviewSize = new Vector2(10.2f, 1.4f);
        public static readonly Vector2 EnlargedCardCenter = new Vector2(-6.9f, 0.4f);
        public const float EnlargedCardWidth = 2.0f;
        /// <summary>
        /// 토스트 자리: 미리보기 띠와 같은 가운데 아래. 옛 자리(4.2, -2.2)는 화면에서 제거 칸·카드 칸 가격 원 줄(y 약 773)과 겹쳤다.
        /// 띠 위로(카메라 쪽) 얹히고, 글자 폭 한도(7.0) 안이라 나가기 팻말·체력 간판·가격 원을 덮지 않는다.
        /// </summary>
        public static readonly Vector2 BoardToastCenter = PreviewCenter;
        public static readonly Vector2 BoardWarnCenter = new Vector2(0f, -2.2f);

        /// <summary>가로 방향 칸 번호 → 발밑 XZ. 윗단 6칸, 아랫단 3칸 모두 x 가운데 정렬.</summary>
        public static Vector2 DiceSlotCenter(int index)
        {
            if (index < 0 || index >= DiceSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return new Vector2((index - (DiceSlotCount - 1) * 0.5f) * DiceSlotPitch, DiceFootZ);
        }

        public static Vector2 CardSlotCenter(int index)
        {
            if (index < 0 || index >= CardSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return new Vector2((index - (CardSlotCount - 1) * 0.5f) * CardSlotPitch, CardFootZ);
        }

        /// <summary>9칸 통합 번호(0~5 주사위, 6~8 카드).</summary>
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

        /// <summary>윗단 6칸 총폭의 화면 가로 비율(발밑 깊이 기준 근사, 목표 약 0.7).</summary>
        public static float DiceRowScreenFraction()
        {
            var width = (DiceSlotCount - 1) * DiceSlotPitch + CardWidth;
            var middle = new Vector3(0f, DiceShelfTop + CardHeight * 0.5f, DiceFootZ + CardHeight * 0.5f * Mathf.Sin(StandLean * Mathf.Deg2Rad));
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
