using System.Linq;
using System.Numerics;
using Game.Core.Events;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>이벤트 목표 간판 상태(ART_BIBLE 6.8): 미정·달성·실패 판정과 MeetsGoals 일치.</summary>
    public sealed class EventGoalProgressTests
    {
        // 챕터 한도: 카드 느슨 4, 빡빡 2, 피해 느슨 5, 빡빡 0.
        private static EventChapterBalance Chapter => new EventChapterBalance(1, 4, 2, 5, 0, 10, 20, 12);

        [Test]
        public void LimitGoalsFailAsSoonAsTheLimitIsPassedAndOverkillWaitsForTheEnd()
        {
            var option = new EventOption(EventOptionKind.Battle,
                new[] { EventGoalKind.CardsTight, EventGoalKind.DamageTight, EventGoalKind.Overkill }, EventRewardKind.Card);

            var ongoing = EventRules.EvaluateGoals(option, Chapter, 2, 0, false, false, false);
            Assert.That(ongoing.Select(goal => goal.Status), Is.All.EqualTo(EventGoalStatus.Pending));
            Assert.That(ongoing.Select(goal => goal.Limit), Is.EqualTo(new BigInteger?[] { 2, 0, null }));

            var passed = EventRules.EvaluateGoals(option, Chapter, 3, 1, false, false, false);
            Assert.That(passed.Select(goal => goal.Status),
                Is.EqualTo(new[] { EventGoalStatus.Failed, EventGoalStatus.Failed, EventGoalStatus.Pending }));

            var wonWithOverkill = EventRules.EvaluateGoals(option, Chapter, 2, 0, true, true, false);
            Assert.That(wonWithOverkill.Select(goal => goal.Status), Is.All.EqualTo(EventGoalStatus.Met));

            var wonWithout = EventRules.EvaluateGoals(option, Chapter, 2, 0, false, true, false);
            Assert.That(wonWithout.Last().Status, Is.EqualTo(EventGoalStatus.Failed));

            var lost = EventRules.EvaluateGoals(option, Chapter, 1, 0, false, false, true);
            Assert.That(lost.Select(goal => goal.Status), Is.All.EqualTo(EventGoalStatus.Failed));
        }

        [Test]
        public void AllGoalsMetOnVictoryExactlyWhenMeetsGoalsSaysSo()
        {
            string[] kinds =
            {
                EventGoalKind.CardsLoose, EventGoalKind.CardsTight, EventGoalKind.DamageLoose, EventGoalKind.DamageTight,
                EventGoalKind.Overkill
            };
            var options = kinds.Select(kind => new[] { kind })
                .Concat(new[] { new[] { EventGoalKind.CardsTight, EventGoalKind.Overkill } })
                .Concat(new[] { new[] { EventGoalKind.DamageTight, EventGoalKind.CardsLoose } })
                .Select(goals => new EventOption(EventOptionKind.Battle, goals, EventRewardKind.Card));

            foreach (var option in options)
            for (int cards = 0; cards <= 6; cards++)
            for (int damage = 0; damage <= 7; damage++)
            foreach (bool overkill in new[] { false, true })
            {
                var goals = EventRules.EvaluateGoals(option, Chapter, cards, damage, overkill, true, false);
                bool allMet = goals.All(goal => goal.Status == EventGoalStatus.Met);
                Assert.That(allMet, Is.EqualTo(EventRules.MeetsGoals(option, Chapter, cards, damage, overkill)),
                    $"{string.Join("+", option.Goals)} cards {cards} damage {damage} overkill {overkill}");
                Assert.That(goals.Any(goal => goal.Status == EventGoalStatus.Pending), Is.False);
            }
        }
    }
}
