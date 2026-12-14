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
