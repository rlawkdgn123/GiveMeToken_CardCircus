using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Shop;
using Game.Rules.Tests;
using Game.Data.Events;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class EventRulesTests
    {
        [Test]
        public void EventCatalogLoadsEveryOptionAndSamplesThreeDistinctEntriesPerChapter()
        {
            var catalog = EventDataLoader.LoadDefault();
            Assert.That(catalog.Events.Select(entry => entry.Id),
                Is.EqualTo(new[] { "E1", "E2", "E3", "E4", "E5", "E6" }));
            Assert.That(catalog.Events.Select(entry => string.Join("/", entry.Options.Select(option => option.Reward))),
                Is.EqualTo(new[] { "HealthSmall/Card", "HealthSmall/Modification", "HealthLarge/Card",
                    "StrongCard/HealthSmall", "Modification/Card", "StrongCard/Card" }));
            Assert.That(catalog.Events.Single(entry => entry.Id == "E5").Options.All(option =>
                option.Kind == EventOptionKind.Trade && option.Goals.Count == 0), Is.True);

            var picked = catalog.PickChapterEvents(new Random(605));
            Assert.That(picked.Select(entry => entry.Id).Distinct().Count(), Is.EqualTo(3));
            Assert.That(catalog.PickChapterEvents(new Random(605)).Select(entry => entry.Id),
                Is.EqualTo(picked.Select(entry => entry.Id)));
            Assert.That(catalog.LeverageTenths, Is.EqualTo(10));
            Assert.That(catalog.RewardChoiceCount, Is.EqualTo(3));
        }

        [TestCase(1, 6, 4, 4, 2, 10, 20, 12)]
        [TestCase(2, 4, 2, 10, 0, 16, 32, 20)]
        [TestCase(3, 3, 2, 9, 0, 24, 48, 30)]
        public void ChapterThresholdsAndRewardsLoadWithoutScaling(int chapterIndex, int looseCards,
            int tightCards, int looseDamage, int tightDamage, int smallHealth, int largeHealth, int tradeCost)
        {
            var catalog = EventDataLoader.LoadDefault();
            var chapter = catalog.GetChapter(chapterIndex);
            Assert.That(chapter.LooseCardLimit, Is.EqualTo(looseCards));
            Assert.That(chapter.TightCardLimit, Is.EqualTo(tightCards));
            Assert.That(chapter.LooseDamageLimit, Is.EqualTo(looseDamage));
            Assert.That(chapter.TightDamageLimit, Is.EqualTo(tightDamage));
            Assert.That(EventRules.HealthReward(EventRewardKind.HealthSmall, chapter), Is.EqualTo(smallHealth));
            Assert.That(EventRules.HealthReward(EventRewardKind.HealthLarge, chapter), Is.EqualTo(largeHealth));
            Assert.That(EventRules.HealthReward(EventRewardKind.Card, chapter), Is.Null);
            Assert.That(chapter.TradeCost, Is.EqualTo(tradeCost));
        }

        [Test]
        public void MultipleBattleGoalsRequireAllConditionsAndAcceptExactThresholds()
        {
            var catalog = EventDataLoader.LoadDefault();
            var chapter = catalog.GetChapter(2);
            var overkillOption = catalog.Events.Single(entry => entry.Id == "E4").Options[0];
            var damageOption = catalog.Events.Single(entry => entry.Id == "E6").Options[0];
            var looseDamage = catalog.Events.Single(entry => entry.Id == "E2").Options[0];

            Assert.That(EventRules.MeetsGoals(overkillOption, chapter, 2, 4, true), Is.True);
            Assert.That(EventRules.MeetsGoals(overkillOption, chapter, 2, 4, false), Is.False);
            Assert.That(EventRules.MeetsGoals(overkillOption, chapter, 3, 4, true), Is.False);
            Assert.That(EventRules.MeetsGoals(damageOption, chapter, 4, 0, false), Is.True);
            Assert.That(EventRules.MeetsGoals(damageOption, chapter, 4, 1, true), Is.False);
            Assert.That(EventRules.MeetsGoals(damageOption, chapter, 5, 0, false), Is.False);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapter, 4, 10, false), Is.True);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapter, 4, 11, false), Is.False);
            var chapterThree = catalog.GetChapter(3);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapterThree, 4, 9, false), Is.True);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapterThree, 4, 10, false), Is.False);
        }

        private sealed class ScriptedRandom : Random
        {
            private readonly Queue<(int Max, int Draw)> draws;

            public ScriptedRandom(params (int Max, int Draw)[] draws) =>
                this.draws = new Queue<(int Max, int Draw)>(draws);

            public int Remaining => draws.Count;

            public override int Next(int maxValue)
            {
                var draw = draws.Dequeue();
                Assert.That(maxValue, Is.EqualTo(draw.Max));
                return draw.Draw;
            }
        }
    }
}
