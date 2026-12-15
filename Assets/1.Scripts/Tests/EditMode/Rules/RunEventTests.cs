using System;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Progression;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class RunEventTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void WinningEventRestoresEntryHealthAndOnlyMetGoalsEarnAFreeCard(bool meetGoal)
        {
            var reward = new CardDefinition("reward", 3);
            var option = new EventOption(EventOptionKind.Battle,
                new[] { meetGoal ? EventGoalKind.CardsLoose : EventGoalKind.CardsTight }, EventRewardKind.Card);
            var run = EnterEvent(option, reward);
            var before = run.Health;

            Assert.That(run.PreviewEventPayment(0), Is.Null);
            Assert.That(run.EventBattleRestoreHealth, Is.Null, "not in the event battle yet");
            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Battle.Enemy.Tier, Is.EqualTo(EnemyTier.Medium));
            Assert.That(run.Battle.LeverageTenths, Is.EqualTo(10));
            Assert.That(run.EventBattleRestoreHealth, Is.EqualTo((BigInteger?)before));
            run.PlayCard(0);
            run.PlayCard(0);
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(run.Health, Is.Not.EqualTo(before));
            Assert.That(run.EventBattleRestoreHealth, Is.EqualTo((BigInteger?)before), "shown on the win screen before CompleteBattle");
            Assert.That(run.EventBattleHealthReward, Is.Null, "a card reward is not a health reward");
            run.CompleteBattle();

            Assert.That(run.Health, Is.EqualTo(before));
            Assert.That(run.EventBattleRestoreHealth, Is.Null);
            Assert.That(run.LastEventGoalMet, Is.EqualTo(meetGoal));
            Assert.That(run.ShopVisits, Is.Zero);
            if (meetGoal)
            {
                Assert.That(run.Phase, Is.EqualTo(RunPhase.EventReward));
                Assert.That(run.EventCardChoices.Count, Is.EqualTo(3));
                run.ChooseEventCard(0);
                Assert.That(run.Deck.Count, Is.EqualTo(5));
                Assert.That(run.Deck[4], Is.SameAs(reward));
            }
            else
            {
                Assert.That(run.EventCardChoices, Is.Empty);
                Assert.That(run.Deck.Count, Is.EqualTo(4));
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
            Assert.That(run.Health, Is.EqualTo(before));
            Assert.That(run.ShopVisits, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EventBattleWinRestoresFirstThenAddsOnlyTheMetGoalHealthReward(bool meetGoal)
        {
            // T83 / BOSS_EVENT_1 5-1: 일반 승리 보상은 남지 않고 진입 체력으로 복원, 목표 달성 때만 선택지 체력 보상(작은 보상 10)을 더한다.
            var option = new EventOption(EventOptionKind.Battle,
                new[] { meetGoal ? EventGoalKind.CardsLoose : EventGoalKind.CardsTight }, EventRewardKind.HealthSmall);
            var run = EnterEvent(option, new CardDefinition("reward", 3));
            var before = run.Health;

            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Battle.GrantsVictoryReward, Is.False);
            run.PlayCard(0);
            Assert.That(run.EventBattleHealthReward, Is.Null, "not decided while the battle is ongoing");
            var healthBeforeWin = run.Battle.PlayerHealth;
            var win = run.PlayCard(0);
            Assert.That(win.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(win.VictoryReward, Is.EqualTo(BigInteger.Zero), "event battles have no normal victory reward");
            Assert.That(run.Battle.PlayerHealth, Is.EqualTo(healthBeforeWin - 3), "only the card cost, no reward added in battle");
            Assert.That(run.EventBattleRestoreHealth, Is.EqualTo((BigInteger?)before));
            Assert.That(run.EventBattleHealthReward, Is.EqualTo(meetGoal ? (BigInteger?)10 : null));
            var shownFinal = run.EventBattleRestoreHealth.Value + (run.EventBattleHealthReward ?? BigInteger.Zero);
            run.CompleteBattle();

            Assert.That(run.LastEventGoalMet, Is.EqualTo(meetGoal));
            Assert.That(run.Health, Is.EqualTo(meetGoal ? before + 10 : before));
            Assert.That(run.Health, Is.EqualTo(shownFinal), "the win screen preview equals the final health");
            Assert.That(run.EventBattleHealthReward, Is.Null);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
            Assert.That(run.ShopVisits, Is.Zero);
        }

        [Test]
        public void CurrentEventBattleGoalsTrackTheChosenOptionDuringTheEventBattleOnly()
        {
            // 고정 적: 인력 3, 카운트 1, 공격 면 1. 주사위 2. 챕터 한도: 카드 빡빡 1, 피해 느슨 6.
            var option = new EventOption(EventOptionKind.Battle,
                new[] { EventGoalKind.CardsTight, EventGoalKind.DamageLoose, EventGoalKind.Overkill }, EventRewardKind.Card);
            var run = EnterEvent(option, new CardDefinition("reward", 3));
            Assert.That(run.CurrentEventBattleGoals, Is.Null, "not in the event battle yet");
            Assert.That(run.TryChooseEventOption(0), Is.True);

            var start = run.CurrentEventBattleGoals;
            Assert.That(start.Select(goal => goal.Kind),
                Is.EqualTo(new[] { EventGoalKind.CardsTight, EventGoalKind.DamageLoose, EventGoalKind.Overkill }));
            Assert.That(start.Select(goal => goal.Limit), Is.EqualTo(new BigInteger?[] { 1, 6, null }));
            Assert.That(start.Select(goal => goal.Current), Is.EqualTo(new BigInteger?[] { 0, 0, null }));
            Assert.That(start.All(goal => goal.Status == EventGoalStatus.Pending), Is.True);

            run.PlayCard(0); // 피해 2 → 인력 1, 카운트 0 → 적 공격 1
            var middle = run.CurrentEventBattleGoals;
            Assert.That(middle.Select(goal => goal.Current), Is.EqualTo(new BigInteger?[] { 1, 1, null }));
            Assert.That(middle.All(goal => goal.Status == EventGoalStatus.Pending), Is.True);

            run.PlayCard(0); // 피해 2로 승리(오버킬), 카드 2장 > 빡빡 1
            var end = run.CurrentEventBattleGoals;
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(end.Select(goal => goal.Status),
                Is.EqualTo(new[] { EventGoalStatus.Failed, EventGoalStatus.Met, EventGoalStatus.Met }));

            run.CompleteBattle();
            Assert.That(run.LastEventGoalMet, Is.False);
            Assert.That(run.CurrentEventBattleGoals, Is.Null);
        }

        [Test]
        public void TradeChargesOnlyTheChapterCostAndTheChosenModificationDoesNotOpenShop()
        {
            var trade = new EventOption(EventOptionKind.Trade, Array.Empty<string>(), EventRewardKind.Modification);
            var run = EnterEvent(trade, new CardDefinition("reward", 3));
            var before = run.Health;
            var startingTotal = run.Dice[1].Total;
            var preview = run.PreviewEventPayment(0).Value;
            Assert.That(preview.WouldBeFatal, Is.False);
            Assert.That(run.Health, Is.EqualTo(before));

            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Battle, Is.Null);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.EventReward));
            Assert.That(run.Health == before - 12, Is.True);
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.EventModificationChoices.Single().Id, Is.EqualTo(52));
            Assert.That(run.TryChooseEventModification(0, 1, null), Is.False);
            Assert.That(run.GetEventModificationTargets(0).Any(target => target.DieIndex == 1 && target.FaceIndex == 0),
                Is.True);
            Assert.That(run.TryChooseEventModification(0, 1, 0), Is.True);

            Assert.That(run.Dice[1].Total == startingTotal + 3, Is.True);
            Assert.That(run.Deck.Count, Is.EqualTo(4));
            Assert.That(run.Health == before - 12, Is.True);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
            Assert.That(run.ShopVisits, Is.Zero);
        }

        [TestCase(12, 0)]
        [TestCase(11, -1)]
        public void FatalTradeChargesHealthWithoutOpeningReward(int startingHealth, int remainingHealth)
        {
            var trade = new EventOption(EventOptionKind.Trade, Array.Empty<string>(), EventRewardKind.Card);
            var run = EnterEvent(trade, new CardDefinition("reward", 3), startingHealth);
            var preview = run.PreviewEventPayment(0).Value;
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(remainingHealth)));
            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(run.Health, Is.EqualTo(new BigInteger(startingHealth)));

            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Dead));
            Assert.That(run.Deck.Count, Is.EqualTo(4));
            Assert.That(run.EventCardChoices, Is.Empty);
            Assert.That(run.EventModificationChoices, Is.Empty);
            Assert.That(run.PreviewEventPayment(0), Is.Null);
        }

        private static RunProgression EnterEvent(EventOption option, CardDefinition reward, int startingHealth = 30)
        {
            var rows = Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier => new EnemyDefinition(
                $"enemy-{tier}", 1, tier, 3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }));
            var combat = new CombatData(new CombatRules(startingHealth, 10, 50, 1, 5, 2),
                new EnemyCatalog(rows, new[] { EnemyTier.Easy }),
                new CardDefinition("basic", 3, new[] { new CardStep(1, hit: CardHit.Full) }), new BattleSetup(4, 4));
            var rewardCards = new ShopCardSettings(3, 6, 10, new[] { new ShopCardProduct(reward, ShopCardTier.Normal) });
            var shop = new ShopSettings(6, 5, 1, 3, 1, 1, new[] { new ShopProduct(52, ShopTier.Medium) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, rewardCards);
            var events = new EventCatalog(Enumerable.Range(1, 3).Select(index =>
                    new EventDefinition($"fixture-{index}", new[] { option })),
                new[] { new EventChapterBalance(1, 2, 1, 6, 0, 10, 20, 12) }, 3, 10, 3);
            var dice = Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();

            for (int seed = 0; seed < 30; seed++)
            {
                var run = new RunProgression(combat, shop, dice, seed, events);
                run.SelectChapter(1);
                run.ConfirmNodePreview();
                var selected = run.AvailableNodes.FirstOrDefault(node => node.Kind == NodeKind.Event);
                if (selected.Kind == NodeKind.Event)
                {
                    run.SelectNode(selected.Id);
                    return run;
                }
            }
            throw new InvalidOperationException("No fixture seed showed an available event.");
        }
    }
}
