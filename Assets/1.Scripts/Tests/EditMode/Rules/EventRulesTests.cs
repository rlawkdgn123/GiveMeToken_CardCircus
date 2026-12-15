using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Shop;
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
        [TestCase(2, 5, 3, 7, 0, 16, 32, 20)]
        [TestCase(3, 5, 3, 9, 0, 24, 48, 30)]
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

            Assert.That(EventRules.MeetsGoals(overkillOption, chapter, 3, 4, true), Is.True);
            Assert.That(EventRules.MeetsGoals(overkillOption, chapter, 3, 4, false), Is.False);
            Assert.That(EventRules.MeetsGoals(overkillOption, chapter, 4, 4, true), Is.False);
            Assert.That(EventRules.MeetsGoals(damageOption, chapter, 5, 0, false), Is.True);
            Assert.That(EventRules.MeetsGoals(damageOption, chapter, 5, 1, true), Is.False);
            Assert.That(EventRules.MeetsGoals(damageOption, chapter, 6, 0, false), Is.False);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapter, 4, 7, false), Is.True);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapter, 4, 8, false), Is.False);
            var chapterThree = catalog.GetChapter(3);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapterThree, 4, 9, false), Is.True);
            Assert.That(EventRules.MeetsGoals(looseDamage, chapterThree, 4, 10, false), Is.False);
        }

        [Test]
        public void CardRewardUsesShopWeightsAndStrongRewardReplacesOneChoiceIfNeeded()
        {
            var normal = new ShopCardProduct(new CardDefinition("normal", 3), ShopCardTier.Normal);
            var strong = new ShopCardProduct(new CardDefinition("strong", 4), ShopCardTier.Strong);
            var basic = new ShopCardProduct(new CardDefinition("basic", 3), ShopCardTier.Normal, isBasic: true);
            var cards = new ShopCardSettings(3, 6, 10, new[] { normal, strong, basic }, 80, 20);
            var standardDraws = new ScriptedRandom((100, 79), (1, 0), (100, 80), (1, 0), (100, 99), (1, 0));
            var guaranteedDraws = new ScriptedRandom((100, 0), (1, 0), (100, 0), (1, 0), (100, 0), (1, 0),
                (1, 0), (3, 1));

            Assert.That(EventRewards.DrawCards(cards, 3, false, standardDraws).Select(card => card.Id),
                Is.EqualTo(new[] { "normal", "strong", "strong" }));
            Assert.That(EventRewards.DrawCards(cards, 3, true, guaranteedDraws).Select(card => card.Id),
                Is.EqualTo(new[] { "normal", "strong", "normal" }));
            Assert.That(standardDraws.Remaining + guaranteedDraws.Remaining, Is.Zero);
            Assert.That(EventRewards.DrawCards(null, 3, true, new ScriptedRandom()), Is.Empty);
        }

        [Test]
        public void ModificationRewardsExcludeUnavailableAndOutOfTierProductsAndApplyToTheChosenFace()
        {
            var direct = new ShopProduct(52, ShopTier.Medium);
            var settings = new ShopSettings(1, 1, 0, 3, 1, 1, new[] { new ShopProduct(1, ShopTier.Low),
                new ShopProduct(9, ShopTier.Medium), direct, new ShopProduct(57, ShopTier.Rare),
                new ShopProduct(60, ShopTier.Special) }, new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 },
                new[] { new[] { 60, 30, 10 } });
            var dice = Enumerable.Repeat(new SixSidedDie(3, 3, 3, 4, 4, 4), 4).ToArray();

            var choices = EventRewards.DrawModifications(settings, dice, 3, new Random(15));
            Assert.That(choices.Select(product => product.Id), Is.EquivalentTo(new[] { 9, 52 }));
            var targets = EventRewards.GetModificationTargets(direct, dice);
            Assert.That(targets.Count, Is.EqualTo(24));
            Assert.That(targets.Any(target => target.DieIndex == 2 && target.FaceIndex == 5), Is.True);
            Assert.That(EventRewards.TryApplyModification(direct, dice, 2, null, new ScriptedRandom(), out var unchanged),
                Is.False);
            Assert.That(unchanged, Is.SameAs(dice));
            Assert.That(EventRewards.TryApplyModification(direct, dice, 2, 5, new ScriptedRandom(), out var applied),
                Is.True);
            Assert.That(applied[2].Total - dice[2].Total == 3, Is.True);
            Assert.That(applied[2][5] == 7, Is.True);
            Assert.That(applied.Where((die, index) => index != 2).All(die => ReferenceEquals(die, dice[0])), Is.True);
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
