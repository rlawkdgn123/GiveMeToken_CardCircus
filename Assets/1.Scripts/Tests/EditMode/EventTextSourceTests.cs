using System;
using Game.Core.Events;
using Game.Presentation.Common;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    public sealed class EventTextSourceTests
    {
        private static readonly EventChapterBalance ChapterTwo = new EventChapterBalance(2, 5, 3, 7, 0, 16, 32, 20);

        [TestCase("ko", "받은 피해 7 이하 → 체력 +16",
            "피해 없이 처치 + 카드 5장 이내로 처치 → 강한 카드 포함 4장 중 1장 선택",
            "카드 3장 이내로 처치 + 오버킬로 처치 → 카드 4장 중 1장 선택")]
        [TestCase("en", "Take 7 damage or less → Health +16",
            "Defeat it without taking damage + Defeat it within 5 cards → Choose 1 of 4 cards, at least one strong",
            "Defeat it within 3 cards + Finish with overkill → Choose 1 of 4 cards")]
        public void BattleOptionsUseChapterThresholdsConfiguredChoiceCountAndGoalOrder(string locale,
            string expectedHealth, string expectedStrongCard, string expectedCard)
        {
            var damage = BattleOption(EventRewardKind.HealthSmall, EventGoalKind.DamageLoose);
            var composite = BattleOption(EventRewardKind.StrongCard, EventGoalKind.DamageTight, EventGoalKind.CardsLoose);
            var overkill = BattleOption(EventRewardKind.Card, EventGoalKind.CardsTight, EventGoalKind.Overkill);
            var catalog = Catalog(4, damage, composite);
            var text = TextIn(locale);

            Assert.That(text.DescribeOption(damage, catalog.GetChapter(2), catalog.RewardChoiceCount),
                Is.EqualTo(expectedHealth));
            Assert.That(text.DescribeOption(composite, catalog.GetChapter(2), catalog.RewardChoiceCount),
                Is.EqualTo(expectedStrongCard));
            Assert.That(text.DescribeOption(overkill, catalog.GetChapter(2), catalog.RewardChoiceCount),
                Is.EqualTo(expectedCard));
        }

        [TestCase("ko", "체력 20을 내고 → 주사위 개조 3개 중 1개 무료 선택", "체력 20을 냈다.",
            "목표 달성: 체력이 되돌아오고 보상을 받는다.", "목표 미달: 체력이 되돌아온다. 보상 없음.")]
        [TestCase("en", "Pay 20 health for → Choose 1 of 3 dice upgrades for free", "You paid 20 health.",
            "Goal met: health is restored and you get the reward.", "Goal missed: health is restored. No reward.")]
        public void TradeAndBattleResultTextUsesBothLocalizedTables(string locale, string expectedOption,
            string expectedTrade, string expectedWin, string expectedMiss)
        {
            var trade = new EventOption(EventOptionKind.Trade, Array.Empty<string>(), EventRewardKind.Modification);
            var catalog = Catalog(3, trade);
            var chapter = catalog.GetChapter(2);
            var text = TextIn(locale);

            Assert.That(text.DescribeOption(trade, chapter, catalog.RewardChoiceCount), Is.EqualTo(expectedOption));
            Assert.That(text.DescribeTradeResult(chapter), Is.EqualTo(expectedTrade));
            Assert.That(text.DescribeBattleResult(true), Is.EqualTo(expectedWin));
            Assert.That(text.DescribeBattleResult(false), Is.EqualTo(expectedMiss));
        }

        [TestCase("ko", "이벤트 ")]
        [TestCase("en", "Event ")]
        public void EveryEventNameUsesItsIdKey(string locale, string expectedPrefix)
        {
            var text = TextIn(locale);
            var option = BattleOption(EventRewardKind.HealthSmall, EventGoalKind.CardsLoose);
            for (int index = 1; index <= 6; index++)
            {
                var definition = new EventDefinition("E" + index, new[] { option });
                Assert.That(text.GetName(definition), Is.EqualTo(expectedPrefix + index));
            }
        }

        private static EventOption BattleOption(string reward, params string[] goals) =>
            new EventOption(EventOptionKind.Battle, goals, reward);

        private static EventCatalog Catalog(int choiceCount, params EventOption[] options) =>
            new EventCatalog(new[] { new EventDefinition("E6", options) }, new[] { ChapterTwo }, 1, 10, choiceCount);

        private static EventTextSource TextIn(string locale)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection("UI");
            var table = (StringTable)collection.GetTable(locale);
            return new EventTextSource((key, fallback) =>
            {
                var value = table.GetEntry(key)?.LocalizedValue;
                Assert.That(value, Is.Not.Null.And.Not.Empty, key);
                return value;
            });
        }
    }
}
