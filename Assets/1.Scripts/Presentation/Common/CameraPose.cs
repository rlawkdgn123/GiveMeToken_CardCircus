using System.Collections;
using UnityEngine;

namespace Game.Presentation.Common
{
    /// <summary>
    /// 카메라 자세. 절대 좌표 대신 「바라볼 점 + 거리 + pitch/yaw + FOV」로 정해, 화면을 보며 값만 바꾸게 한다.
    /// ART_BIBLE §5: FOV 35 통일, pitch는 단계마다(처음 값, 확정 아님).
    /// </summary>
    public readonly struct CameraPose
    {
        public const float DefaultFov = 35f;
        public const float BattlePitch = 40f;
        public const float ShopPitch = 50f;
        public const float SelectPitch = 30f;

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float Fov { get; }

        public CameraPose(Vector3 position, Quaternion rotation, float fov)
        {
            Position = position;
            Rotation = rotation;
            Fov = fov;
        }

        /// <summary>target을 바라보며 pitch만큼 내려다보고, yaw는 월드 Y축 회전(0 = +Z 방향을 봄).</summary>
        public static CameraPose Orbit(Vector3 target, float distance, float pitchDegrees, float yawDegrees = 0f,
            float fov = DefaultFov)
        {
            var rotation = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
            var position = target - rotation * Vector3.forward * distance;
            return new CameraPose(position, rotation, fov);
        }

        public void ApplyTo(Camera camera)
        {
            camera.transform.SetPositionAndRotation(Position, Rotation);
            camera.fieldOfView = Fov;
        }

        public static CameraPose Blend(CameraPose a, CameraPose b, float t) => new CameraPose(
            Vector3.LerpUnclamped(a.Position, b.Position, t),
            Quaternion.SlerpUnclamped(a.Rotation, b.Rotation, t),
            Mathf.LerpUnclamped(a.Fov, b.Fov, t));

        /// <summary>단계 전환 블렌드(0.6초 안팎, ease-in-out). 즉시 컷은 쓰지 않는다.</summary>
        public static IEnumerator BlendTo(Camera camera, CameraPose to, float duration = 0.6f)
        {
            var from = new CameraPose(camera.transform.position, camera.transform.rotation, camera.fieldOfView);
            return Tween.Run(duration, Ease.InOutCubic, t =>
            {
                if (camera != null) Blend(from, to, t).ApplyTo(camera);
            });
        }
    }
}
