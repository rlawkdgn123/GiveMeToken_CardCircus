using System;
using System.Numerics;

namespace Game.Core.Events
{
    /// <summary>이벤트 전투 목표 한 줄의 상태(ART_BIBLE 6.8 목표 간판). 화면은 이 값을 그대로 표시한다.</summary>
    public enum EventGoalStatus
    {
        /// <summary>아직 정해지지 않았다(전투 진행 중).</summary>
        Pending,
        Met,
        Failed
    }

    /// <summary>
    /// 이벤트 전투 목표 한 줄. Kind는 EventGoalKind 상수, Limit는 챕터 상수(오버킬은 null),
    /// Current는 지금까지의 값(카드 목표 = 제출한 카드 수, 피해 목표 = 받은 피해, 오버킬은 null).
    /// </summary>
    public sealed class EventGoalProgress
    {
        public string Kind { get; }
        public BigInteger? Limit { get; }
        public BigInteger? Current { get; }
        public EventGoalStatus Status { get; }

        public bool IsCardGoal => Kind == EventGoalKind.CardsLoose || Kind == EventGoalKind.CardsTight;
        public bool IsDamageGoal => Kind == EventGoalKind.DamageLoose || Kind == EventGoalKind.DamageTight;

        public EventGoalProgress(string kind, BigInteger? limit, BigInteger? current, EventGoalStatus status)
        {
            Kind = kind ?? throw new ArgumentNullException(nameof(kind));
            Limit = limit;
            Current = current;
            Status = status;
        }
    }
}
