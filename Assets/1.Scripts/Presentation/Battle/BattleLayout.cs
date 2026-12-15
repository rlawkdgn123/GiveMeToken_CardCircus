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
        public static readonly Zone EnemyZone = new Zone("Enemy", 0f, 3.15f, 13.6f, 2.4f);
        public static readonly Zone OpponentDiceZone = new Zone("OpponentDice", 0f, 1.96f, 6.05f, 1.25f);
        public static readonly Zone PlayerDiceZone = new Zone("PlayerDice", 0f, 0.30f, 6.4f, 1.35f);
        // 선택과 호버가 겹쳐도 손패 위로 번호가 남도록 각 홈 왼쪽에 둔다.
        public static readonly Vector3 NumberPlateOffset = new Vector3(-0.69f, 0.035f, -0.10f);
        public static readonly Zone SubmitZone = new Zone("Submit", 4.18f, 0.1f, 1.86f, 2.4f);
        public static readonly Zone HandZone = new Zone("Hand", 0f, -3.8f, 7.3f, 2.1f);

        public static readonly Zone[] OutlinedZones =
        {
            OpponentDiceZone, PlayerDiceZone, SubmitZone
        };

        public static readonly Vector2 EnemyStandeeSpot = new Vector2(0f, 3.2f);
        // 키가 큰 보스는 호흡 중에도 판 상단이 화면 안에 남도록 앞쪽에 세운다.
        public static readonly Vector2 BossStandeeSpot = new Vector2(0f, 2.9f);
        public static readonly Vector2 EnemyInfoBoardSpot = new Vector2(4.18f, 3.05f);
        public static readonly Vector2 HealthMeterSpot = new Vector2(-4.85f, -0.78f);
        public static readonly Vector2 DrawPileSpot = new Vector2(-4.85f, -3.17f);
        public static readonly Vector2 DiscardPileSpot = new Vector2(4.85f, -3.17f);
        public static readonly Vector2 PassObjectSpot = new Vector2(6.03f, -0.8f);
        // 체력 왼쪽에 나란히 놓아 간판 위의 결제 미리보기와 증감 숫자를 비워 둔다.
        public static readonly Vector2 RerollStackSpot = new Vector2(-6.85f, HealthMeterSpot.y);
        public const float RerollStackHeight = 0.67f;
        public static readonly Vector2 GoalBoardSpot = new Vector2(-6.6f, 2.7f);

        /// <summary>손패 부채꼴/주사위 자리 좌표를 계산할 때 쓰는 보조(P2·P3).</summary>
        public static Vector3 OnTable(Vector2 spot, float height = 0f) => new Vector3(spot.x, height, spot.y);
    }
}
