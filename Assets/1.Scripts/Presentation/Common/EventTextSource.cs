using System;
using System.Globalization;
using System.Linq;
using Game.Core.Events;

namespace Game.Presentation.Common
{
    public sealed class EventTextSource
    {
        private readonly Func<string, string, string> lookup;

        public EventTextSource(Func<string, string, string> lookup = null)
        {
            this.lookup = lookup ?? UiText.Get;
        }

        public string GetName(EventDefinition definition)
        {
            if (definition == null)
                throw new ArgumentNullException(nameof(definition));

            string id = definition.Id;
            var fallback = id.Length > 1 && id[0] == 'E' &&
                int.TryParse(id.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    ? "이벤트 " + BigNumberFormat.ToText(number)
                    : "이벤트";
            return lookup($"event.{id}.name", fallback);
        }

        public string DescribeOption(EventOption option, EventChapterBalance chapter, int rewardChoiceCount)
        {
            if (option == null)
                throw new ArgumentNullException(nameof(option));
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            if (rewardChoiceCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(rewardChoiceCount));

            string requirement = option.Kind == EventOptionKind.Trade
                ? FillNumber("event.trade.cost", "체력 {n}을 내고", chapter.TradeCost)
                : string.Join(" " + lookup("event.goal.and", "+") + " ",
                    option.Goals.Select(goal => DescribeGoal(goal, chapter)));

            return requirement + " → " + DescribeReward(option.Reward, chapter, rewardChoiceCount);
        }

        public string DescribeBattleResult(bool goalMet) => goalMet
            ? lookup("event.result.win", "목표 달성: 체력이 되돌아오고 보상을 받는다.")
            : lookup("event.result.miss", "목표 미달: 체력이 되돌아온다. 보상 없음.");

        public string DescribeTradeResult(EventChapterBalance chapter)
        {
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            return FillNumber("event.result.trade", "체력 {n}을 냈다.", chapter.TradeCost);
        }

        /// <summary>목표 한 줄(이벤트 선택지 간판의 목표 줄, ART_BIBLE 6.8). 한도는 챕터 상수 그대로.</summary>
        public string DescribeGoalLine(string goal, EventChapterBalance chapter)
        {
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            return DescribeGoal(goal, chapter);
        }

        /// <summary>보상 한 줄(이벤트 선택지 간판의 보상 줄, ART_BIBLE 6.8). 체력 보상은 챕터 상수, 후보 수는 코어 값 그대로.</summary>
        public string DescribeRewardLine(string reward, EventChapterBalance chapter, int rewardChoiceCount)
        {
            if (chapter == null)
                throw new ArgumentNullException(nameof(chapter));
            if (rewardChoiceCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(rewardChoiceCount));
            return DescribeReward(reward, chapter, rewardChoiceCount);
        }

        private string DescribeGoal(string goal, EventChapterBalance chapter)
        {
            switch (goal)
            {
                case EventGoalKind.CardsLoose:
                    return FillNumber("event.goal.cards", "카드 {n}장 이내로 처치", chapter.LooseCardLimit);
                case EventGoalKind.CardsTight:
                    return FillNumber("event.goal.cards", "카드 {n}장 이내로 처치", chapter.TightCardLimit);
                case EventGoalKind.DamageLoose:
                    return DescribeDamageGoal(chapter.LooseDamageLimit);
                case EventGoalKind.DamageTight:
                    return DescribeDamageGoal(chapter.TightDamageLimit);
                case EventGoalKind.Overkill:
                    return lookup("event.goal.overkill", "오버킬로 처치");
                default:
                    throw new ArgumentOutOfRangeException(nameof(goal), goal, "Unknown event goal.");
            }
        }

        private string DescribeDamageGoal(int limit) => limit == 0
            ? lookup("event.goal.damage_zero", "피해 없이 처치")
            : FillNumber("event.goal.damage", "받은 피해 {n} 이하", limit);

        private string DescribeReward(string reward, EventChapterBalance chapter, int choiceCount)
        {
            if (EventRules.HealthReward(reward, chapter) is int health)
                return FillNumber("event.reward.health", "체력 +{n}", health);

            switch (reward)
            {
                case EventRewardKind.Card:
                    return FillNumber("event.reward.card", "카드 {n}장 중 1장 선택", choiceCount);
                case EventRewardKind.StrongCard:
                    return FillNumber("event.reward.strong_card", "강한 카드 포함 {n}장 중 1장 선택", choiceCount);
                case EventRewardKind.Modification:
                    return FillNumber("event.reward.dice", "주사위 개조 {n}개 중 1개 무료 선택", choiceCount);
                default:
                    throw new ArgumentOutOfRangeException(nameof(reward), reward, "Unknown event reward.");
            }
        }

        private string FillNumber(string key, string fallback, int value) =>
            lookup(key, fallback).Replace("{n}", BigNumberFormat.ToText(value));
    }
}
