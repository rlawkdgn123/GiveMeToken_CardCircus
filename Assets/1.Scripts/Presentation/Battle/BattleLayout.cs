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

        // 위(적) → 가운데(주사위·제출) → 아래(손패) 세 띠. 적 구역이 화면 위쪽 약 45 %를 차지하게 잡았다.
        public static readonly Zone EnemyZone = new Zone("Enemy", 0f, 3.1f, 15f, 2.8f);
        public static readonly Zone OpponentDiceZone = new Zone("OpponentDice", -1.5f, 1.0f, 9f, 1.1f);
        public static readonly Zone PlayerDiceZone = new Zone("PlayerDice", -1.5f, -0.4f, 9f, 1.3f);
        public static readonly Zone SubmitZone = new Zone("Submit", 5.2f, -0.1f, 4.4f, 2.6f);
        public static readonly Zone HandZone = new Zone("Hand", 0f, -3.4f, 10f, 2.0f);

        public static readonly Zone[] OutlinedZones =
        {
            EnemyZone, OpponentDiceZone, PlayerDiceZone, SubmitZone, HandZone
        };

        // 테이블 사물 자리(XZ, y는 사물이 정한다).
        public static readonly Vector2 EnemyStandeeSpot = new Vector2(0f, 3.4f);
        public static readonly Vector2 EnemyInfoBoardSpot = new Vector2(5.5f, 3.2f);
        public static readonly Vector2 HealthMeterSpot = new Vector2(-6.8f, -1.3f);
        public static readonly Vector2 DrawPileSpot = new Vector2(-6.2f, -2.9f);
        public static readonly Vector2 DiscardPileSpot = new Vector2(6.2f, -2.9f);
        public static readonly Vector2 PassObjectSpot = new Vector2(6.8f, -1.3f);
        public static readonly Vector2 RerollStackSpot = new Vector2(-6.8f, 0.3f);
        public static readonly Vector2 GoalBoardSpot = new Vector2(6.8f, 1.0f);

        /// <summary>손패 부채꼴/주사위 자리 좌표를 계산할 때 쓰는 보조(P2·P3).</summary>
        public static Vector3 OnTable(Vector2 spot, float height = 0f) => new Vector3(spot.x, height, spot.y);
    }
}
