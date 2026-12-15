using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Events
{
    public static class EventRules
    {
        private static readonly Dictionary<string, Func<EventChapterBalance, int, BigInteger, bool, bool>> Goals =
            new Dictionary<string, Func<EventChapterBalance, int, BigInteger, bool, bool>>(StringComparer.Ordinal)
            {
                [EventGoalKind.CardsLoose] = (balance, cards, damage, overkill) => cards <= balance.LooseCardLimit,
                [EventGoalKind.CardsTight] = (balance, cards, damage, overkill) => cards <= balance.TightCardLimit,
                [EventGoalKind.DamageLoose] = (balance, cards, damage, overkill) => damage <= balance.LooseDamageLimit,
                [EventGoalKind.DamageTight] = (balance, cards, damage, overkill) => damage <= balance.TightDamageLimit,
                [EventGoalKind.Overkill] = (balance, cards, damage, overkill) => overkill
            };

        internal static bool IsKnownGoal(string goal) => goal != null && Goals.ContainsKey(goal);

        public static bool MeetsGoals(EventOption option, EventChapterBalance chapter, int cardsSubmitted,
            BigInteger damageTaken, bool overkill)
        {
            if (option == null)
                throw new ArgumentNullException(nameof(option));
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            if (option.Kind != EventOptionKind.Battle)
                throw new ArgumentException("Battle goals apply only to battle options.", nameof(option));
            if (cardsSubmitted < 0)
                throw new ArgumentOutOfRangeException(nameof(cardsSubmitted));
            if (damageTaken.Sign < 0)
                throw new ArgumentOutOfRangeException(nameof(damageTaken));

            return option.Goals.All(goal => Goals[goal](chapter, cardsSubmitted, damageTaken, overkill));
        }

        /// <summary>
        /// 이벤트 전투 중 목표별 진행 상태(ART_BIBLE 6.8). 카드·피해 목표는 값이 줄지 않으므로 한도를 넘는 순간 실패로 확정하고,
        /// 승리 때 한도 안이면 달성이다. 오버킬은 승리 때만 정해진다. 사망하면 모두 실패다.
        /// 승리 상태에서 모든 줄이 Met인 것은 MeetsGoals와 같다.
        /// </summary>
        public static IReadOnlyList<EventGoalProgress> EvaluateGoals(EventOption option, EventChapterBalance chapter,
            int cardsSubmitted, BigInteger damageTaken, bool overkill, bool battleWon, bool battleLost)
        {
            if (option == null)
                throw new ArgumentNullException(nameof(option));
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            if (option.Kind != EventOptionKind.Battle)
                throw new ArgumentException("Battle goals apply only to battle options.", nameof(option));
            if (battleWon && battleLost)
                throw new ArgumentException("A battle cannot be both won and lost.");

            var result = new List<EventGoalProgress>(option.Goals.Count);
            foreach (var goal in option.Goals)
            {
                BigInteger? limit;
                BigInteger? current;
                switch (goal)
                {
                    case EventGoalKind.CardsLoose:
                        limit = chapter.LooseCardLimit;
                        current = cardsSubmitted;
                        break;
                    case EventGoalKind.CardsTight:
                        limit = chapter.TightCardLimit;
                        current = cardsSubmitted;
                        break;
                    case EventGoalKind.DamageLoose:
                        limit = chapter.LooseDamageLimit;
                        current = damageTaken;
                        break;
                    case EventGoalKind.DamageTight:
                        limit = chapter.TightDamageLimit;
                        current = damageTaken;
                        break;
                    case EventGoalKind.Overkill:
                        limit = null;
                        current = null;
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown event goal '{goal}'.");
                }

                EventGoalStatus status;
                if (battleLost)
                    status = EventGoalStatus.Failed;
                else if (limit.HasValue && current.Value > limit.Value)
                    status = EventGoalStatus.Failed;
                else if (!battleWon)
                    status = EventGoalStatus.Pending;
                else
                    status = Goals[goal](chapter, cardsSubmitted, damageTaken, overkill)
                        ? EventGoalStatus.Met
                        : EventGoalStatus.Failed;

                result.Add(new EventGoalProgress(goal, limit, current, status));
            }

            return result.AsReadOnly();
        }

        public static int? HealthReward(string reward, EventChapterBalance chapter)
        {
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            switch (reward)
            {
                case EventRewardKind.HealthSmall: return chapter.SmallHealthReward;
                case EventRewardKind.HealthLarge: return chapter.LargeHealthReward;
                default: return null;
            }
        }
    }
}
