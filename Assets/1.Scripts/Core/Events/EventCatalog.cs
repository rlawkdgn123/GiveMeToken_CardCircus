using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core.Events
{
    public enum EventOptionKind { Battle, Trade }

    public static class EventGoalKind
    {
        public const string CardsLoose = "CardsLoose";
        public const string CardsTight = "CardsTight";
        public const string DamageLoose = "DamageLoose";
        public const string DamageTight = "DamageTight";
        public const string Overkill = "Overkill";
    }

    public static class EventRewardKind
    {
        public const string HealthSmall = "HealthSmall";
        public const string HealthLarge = "HealthLarge";
        public const string Card = "Card";
        public const string StrongCard = "StrongCard";
        public const string Modification = "Modification";

        internal static bool IsKnown(string reward) => reward == HealthSmall || reward == HealthLarge
            || reward == Card || reward == StrongCard || reward == Modification;
    }

    public sealed class EventOption
    {
        public EventOptionKind Kind { get; }
        public IReadOnlyList<string> Goals { get; }
        public string Reward { get; }

        public EventOption(EventOptionKind kind, IEnumerable<string> goals, string reward)
        {
            var goalKeys = (goals ?? throw new ArgumentNullException(nameof(goals))).ToArray();
            if (goalKeys.Any(goal => !EventRules.IsKnownGoal(goal)) ||
                goalKeys.Distinct(StringComparer.Ordinal).Count() != goalKeys.Length)
                throw new ArgumentException("Use distinct registered event goals.", nameof(goals));
            if (!Enum.IsDefined(typeof(EventOptionKind), kind) || (kind == EventOptionKind.Battle) != (goalKeys.Length > 0))
                throw new ArgumentException("Battle options require goals and trades have no battle goals.", nameof(kind));
            if (!EventRewardKind.IsKnown(reward))
                throw new ArgumentException("Use a registered event reward.", nameof(reward));

            Kind = kind;
            Goals = Array.AsReadOnly(goalKeys);
            Reward = reward;
        }
    }

    public sealed class EventDefinition
    {
        public string Id { get; }
        public IReadOnlyList<EventOption> Options { get; }

        public EventDefinition(string id, IEnumerable<EventOption> options)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("An event ID is required.", nameof(id));

            var entries = (options ?? throw new ArgumentNullException(nameof(options))).ToArray();
            if (entries.Length < 1 || entries.Length > 2 || entries.Any(option => option == null))
                throw new ArgumentException("An event requires one or two options.", nameof(options));

            Id = id;
            Options = Array.AsReadOnly(entries);
        }
    }

    public sealed class EventChapterBalance
    {
        public int Chapter { get; }
        public int LooseCardLimit { get; }
        public int TightCardLimit { get; }
        public int LooseDamageLimit { get; }
        public int TightDamageLimit { get; }
        public int SmallHealthReward { get; }
        public int LargeHealthReward { get; }
        public int TradeCost { get; }

        public EventChapterBalance(int chapter, int looseCardLimit, int tightCardLimit,
            int looseDamageLimit, int tightDamageLimit, int smallHealthReward, int largeHealthReward, int tradeCost)
        {
            if (chapter <= 0)
                throw new ArgumentOutOfRangeException(nameof(chapter));
            if (tightCardLimit < 0 || looseCardLimit < tightCardLimit)
                throw new ArgumentException("Card limits must be nonnegative and ordered.");
            if (tightDamageLimit < 0 || looseDamageLimit < tightDamageLimit)
                throw new ArgumentException("Damage limits must be nonnegative and ordered.");
            if (smallHealthReward <= 0 || largeHealthReward < smallHealthReward)
                throw new ArgumentException("Health rewards must be positive and ordered.");
            if (tradeCost <= 0)
                throw new ArgumentOutOfRangeException(nameof(tradeCost));

            Chapter = chapter;
            LooseCardLimit = looseCardLimit;
            TightCardLimit = tightCardLimit;
            LooseDamageLimit = looseDamageLimit;
            TightDamageLimit = tightDamageLimit;
            SmallHealthReward = smallHealthReward;
            LargeHealthReward = largeHealthReward;
            TradeCost = tradeCost;
        }
    }

    public sealed class EventCatalog
    {
        private readonly Dictionary<int, EventChapterBalance> byChapter;

        public IReadOnlyList<EventDefinition> Events { get; }
        public IReadOnlyList<EventChapterBalance> Chapters { get; }
        public int EventsPerChapter { get; }
        public int LeverageTenths { get; }
        public int RewardChoiceCount { get; }

        public EventCatalog(IEnumerable<EventDefinition> events, IEnumerable<EventChapterBalance> chapters,
            int eventsPerChapter, int leverageTenths, int rewardChoiceCount)
        {
            var eventRows = (events ?? throw new ArgumentNullException(nameof(events))).ToArray();
            var chapterRows = (chapters ?? throw new ArgumentNullException(nameof(chapters))).ToArray();
            if (eventRows.Any(entry => entry == null) ||
                eventRows.Select(entry => entry.Id).Distinct(StringComparer.Ordinal).Count() != eventRows.Length)
                throw new ArgumentException("Event IDs must be unique.", nameof(events));
            if (chapterRows.Length == 0 || chapterRows.Any(entry => entry == null) ||
                chapterRows.Select(entry => entry.Chapter).Distinct().Count() != chapterRows.Length)
                throw new ArgumentException("Supply a distinct balance row for each chapter.", nameof(chapters));
            if (eventsPerChapter <= 0 || eventsPerChapter > eventRows.Length)
                throw new ArgumentOutOfRangeException(nameof(eventsPerChapter));
            if (leverageTenths <= 0)
                throw new ArgumentOutOfRangeException(nameof(leverageTenths));
            if (rewardChoiceCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(rewardChoiceCount));

            Events = Array.AsReadOnly(eventRows.OrderBy(entry => entry.Id, StringComparer.Ordinal).ToArray());
            Chapters = Array.AsReadOnly(chapterRows.OrderBy(entry => entry.Chapter).ToArray());
            byChapter = Chapters.ToDictionary(entry => entry.Chapter);
            EventsPerChapter = eventsPerChapter;
            LeverageTenths = leverageTenths;
            RewardChoiceCount = rewardChoiceCount;
        }

        public EventChapterBalance GetChapter(int chapter)
        {
            if (!byChapter.TryGetValue(chapter, out var entry))
                throw new ArgumentOutOfRangeException(nameof(chapter), $"Chapter {chapter} has no event balance.");
            return entry;
        }

        public IReadOnlyList<EventDefinition> PickChapterEvents(Random random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var pool = Events.ToArray();
            var result = new EventDefinition[EventsPerChapter];
            for (int index = 0; index < result.Length; index++)
            {
                int selected = random.Next(index, pool.Length);
                result[index] = pool[selected];
                pool[selected] = pool[index];
            }
            return Array.AsReadOnly(result);
        }
    }
}
