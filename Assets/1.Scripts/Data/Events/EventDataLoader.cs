using System;
using System.Linq;
using Game.Core.Events;
using UnityEngine;

namespace Game.Data.Events
{
    public static class EventDataLoader
    {
        private const string DefaultResource = "CardCircus/EventBalance";

        public static EventCatalog LoadDefault()
        {
            var asset = Resources.Load<TextAsset>(DefaultResource);
            if (asset == null)
                throw new InvalidOperationException($"Event balance resource '{DefaultResource}' was not found.");
            return Load(asset);
        }

        public static EventCatalog Load(TextAsset asset)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            var data = JsonUtility.FromJson<CatalogData>(asset.text);
            if (data?.events == null || data.chapters == null || data.chapters.Any(chapter => chapter == null) ||
                data.events.Any(entry => entry?.options == null || entry.options.Any(option => option?.goals == null)))
                throw new ArgumentException($"Event balance asset '{asset.name}' is incomplete.", nameof(asset));

            return new EventCatalog(data.events.Select(entry => new EventDefinition(entry.id, entry.options.Select(ToOption))),
                data.chapters.Select(chapter => new EventChapterBalance(chapter.chapter, chapter.looseCardLimit,
                    chapter.tightCardLimit, chapter.looseDamageLimit, chapter.tightDamageLimit, chapter.smallHealthReward,
                    chapter.largeHealthReward, chapter.tradeCost)), data.eventsPerChapter, data.leverageTenths,
                data.rewardChoiceCount);
        }

        private static EventOption ToOption(OptionData data)
        {
            if (!Enum.TryParse(data.kind, out EventOptionKind kind) || !Enum.IsDefined(typeof(EventOptionKind), kind))
                throw new ArgumentException($"Unknown event option kind '{data.kind}'.");
            return new EventOption(kind, data.goals, data.reward);
        }

#pragma warning disable CS0649
        [Serializable]
        private sealed class CatalogData
        {
            public int eventsPerChapter;
            public int leverageTenths;
            public int rewardChoiceCount;
            public ChapterData[] chapters;
            public DefinitionData[] events;
        }

        [Serializable]
        private sealed class ChapterData
        {
            public int chapter;
            public int looseCardLimit;
            public int tightCardLimit;
            public int looseDamageLimit;
            public int tightDamageLimit;
            public int smallHealthReward;
            public int largeHealthReward;
            public int tradeCost;
        }

        [Serializable]
        private sealed class DefinitionData
        {
            public string id;
            public OptionData[] options;
        }

        [Serializable]
        private sealed class OptionData
        {
            public string kind;
            public string[] goals;
            public string reward;
        }
#pragma warning restore CS0649
    }
}
