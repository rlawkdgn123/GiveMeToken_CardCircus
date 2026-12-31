using Unity.Scripting.LifecycleManagement;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 전투 테이블 배치 상수(월드 단위). 테이블 평면은 XZ, 플레이어 쪽이 -Z(카메라 쪽), 적 쪽이 +Z.
    /// ART_BIBLE §5·§6.1의 구역을 좌표로 옮긴 처음 값이며, 캡처를 보며 이 파일 한 곳에서만 고친다.
    /// 슬롯 크기 규칙: 슬롯 부모의 localScale이 월드 크기이고, 임시 생성물은 1×1(또는 1×1×1) 기준으로 만든다.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class BattleLayout
    {
        public const float TableWidth = 16f;
        public const float TableDepth = 9f;
        public const float RailThickness = 0.5f;
        public const float RailHeight = 0.35f;

        public static readonly Vector3 CameraTarget = new Vector3(0f, 0f, -0.2f);
        public const float CameraDistance = 15.5f;

        public static CameraPose Pose => CameraPose.Orbit(CameraTarget, CameraDistance, CameraPose.BattlePitch);

        /// <summary>테이블 위 구역(XZ 사각형). 구역 경계선 표시와 배치 기준에 쓴다.</summary>
        public readonly struct Zone
        {
            public string Name { get; }
            public Vector2 Center { get; }
            public Vector2 Size { get; }

            public Zone(string name, float x, float z, float width, float depth)
            {
                Name = name;
                Center = new Vector2(x, z);
                Size = new Vector2(width, depth);
            }
        }

        // 중앙은 손패 → 내 주사위 → 상대 주사위 → 적, 양옆은 자원과 행동 전용이다.
        public const float DiceSpacing = 1.48f;
        public const float HandHeight = 1.04f;
        public const float HandScale = 0.85f;
        /// <summary>
        /// 테이블 당기기(N45 시안 A, ART_BIBLE §6.14.1): 테이블 천·레일·구역선과 그 위 사물 앵커 전부를 카메라 쪽으로 옮긴 Z 이동량.
        /// 카메라(CameraPose·CameraTarget·CameraDistance·pitch)는 그대로다. 시작 값 −1.0이고 캡처를 보며 여기서만 고친다.
        /// </summary>
        public const float TableShiftZ = -1.0f;

        /// <summary>손패 줄은 화면 아래 세이프 영역(5 %) 안에 남도록 테이블보다 덜 따라 옮긴다(시작 값 −0.4).</summary>
        public const float HandShiftZ = -0.4f;

        public static readonly Zone EnemyZone = new Zone("Enemy", 0f, 3.15f + TableShiftZ, 13.6f, 2.4f);
        public static readonly Zone OpponentDiceZone = new Zone("OpponentDice", 0f, 1.96f + TableShiftZ, 6.05f, 1.25f);
        public static readonly Zone PlayerDiceZone = new Zone("PlayerDice", 0f, 0.30f + TableShiftZ, 6.4f, 1.35f);
        // 선택과 호버가 겹쳐도 손패 위로 번호가 남도록 각 홈 왼쪽에 둔다.
        public static readonly Vector3 NumberPlateOffset = new Vector3(-0.69f, 0.035f, -0.10f);
        public static readonly Zone SubmitZone = new Zone("Submit", 4.18f, 0.1f + TableShiftZ, 1.86f, 2.4f);
        public static readonly Zone HandZone = new Zone("Hand", 0f, -3.8f + HandShiftZ, 7.3f, 2.1f);

        public static readonly Zone[] OutlinedZones =
        {
            OpponentDiceZone, PlayerDiceZone, SubmitZone
        };

        // 적 판넬(§6.14.2): 테이블과 따로 움직이는 독립 앵커. 건너편 레일 바깥에 서고 판 아랫부분은 레일 뒤로 숨는다.
        // 일반·엘리트·보스가 같은 자리를 쓴다(옛 EnemyStandeeSpot·BossStandeeSpot 대체).
        public static readonly Vector2 EnemyPanelSpot = new Vector2(0f, 4.1f);
        /// <summary>판 밑변의 높이(테이블 면 기준, 건너편 레일 뒤로 숨는다). 보이는 높이는 이 위로 잰다.</summary>
        public const float EnemyPanelBaseY = -0.4f;
        /// <summary>판을 뒤로 기울이는 각(도, 0~8). 카메라 쪽으로는 Y축으로만 돌린다.</summary>
        public const float EnemyPanelLeanDegrees = 5f;
        /// <summary>
        /// 이름 명판(N45 v2): 판 발치, 건너편 레일 윗면 위에 화면과 평행하게 띄운다(예고 카드 위 끝이 레일 앞면 높이까지 올라와
        /// 레일 앞면 명판을 가렸다). 높이는 테이블 면 기준, Z는 건너편 레일 한가운데(레일 안쪽 면 + 0.45).
        /// </summary>
        public const float EnemyNamePlateY = 0.7f;
        public static float EnemyNamePlateZ => TableDepth * 0.5f + TableShiftZ + 0.45f;

        // 적 정보 간판(§6.14.2): 판넬 오른쪽 아래, 안쪽으로 비스듬히.
        public static readonly Vector2 EnemyInfoBoardSpot = new Vector2(5.0f, 2.4f); // 시작 값 4.6 → 4.8 → 5.0: 덱 행 간판(높이 2.6)과 커진 예고 카드(0.9배)의 4번째 칸이 모서리에서 닿지 않게
        public const float EnemyInfoBoardYawDegrees = 14f;

        // 예고 카드 칸과 적 덱·버린 더미(§6.14.3): 테이블 건너편, 상대 주사위 줄 뒤.
        public const float ForecastRowZ = 2.6f;
        public const float ForecastSlotSpacing = 1.3f;
        public const int ForecastBaseSlotCount = 3;
        public const float ForecastTiltDegrees = 30f;            // 앞면을 위로 플레이어 쪽으로 세우는 각
        public const float ForecastCardScale = HandScale * 0.9f; // 손패 카드의 0.9배(v2: 0.7배는 720p에서 이름이 안 읽혔다)
        public static readonly Vector2 EnemyDeckPileSpot = new Vector2(-3.0f, ForecastRowZ);
        public static readonly Vector2 EnemyDiscardPileSpot = new Vector2(-4.8f, ForecastRowZ);
        // 적 제출 자리: 상대 주사위 줄 왼쪽(시작 값 X −4.2, 상대 주사위 줄과 같은 Z).
        public static readonly Vector2 EnemySubmitSpot = new Vector2(-4.2f, OpponentDiceZone.Center.y);

        public static readonly Vector2 HealthMeterSpot = new Vector2(-4.85f, -0.78f + TableShiftZ);
        public static readonly Vector2 DrawPileSpot = new Vector2(-4.85f, -2.98f + TableShiftZ);
        public static readonly Vector2 DiscardPileSpot = new Vector2(4.85f, -2.98f + TableShiftZ);
        public static readonly Vector2 PassObjectSpot = new Vector2(6.03f, -0.8f + TableShiftZ);
        // 체력 왼쪽에 나란히 놓아 간판 위의 결제 미리보기와 증감 숫자를 비워 둔다.
        public static readonly Vector2 RerollStackSpot = new Vector2(-6.85f, HealthMeterSpot.y);
        public const float RerollStackHeight = 0.67f;
        public static readonly Vector2 GoalBoardSpot = new Vector2(-6.6f, 2.7f + TableShiftZ);

        /// <summary>손패 부채꼴/주사위 자리 좌표를 계산할 때 쓰는 보조(P2·P3).</summary>
        public static Vector3 OnTable(Vector2 spot, float height = 0f) => new Vector3(spot.x, height, spot.y);
    }
}
