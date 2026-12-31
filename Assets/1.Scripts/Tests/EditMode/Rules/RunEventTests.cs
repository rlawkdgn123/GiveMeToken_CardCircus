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
using static Game.Rules.Tests.TestCards;

namespace Game.Project.Tests
{
    public sealed class RunEventTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void WinningEventRestoresEntryHealthAndOnlyMetGoalsEarnAFreeCard(bool meetGoal)
        {
            var reward = Reward();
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
                Assert.That(run.Deck.Count, Is.EqualTo(6));
                Assert.That(run.Deck[5], Is.SameAs(reward));
            }
            else
            {
                Assert.That(run.EventCardChoices, Is.Empty);
                Assert.That(run.Deck.Count, Is.EqualTo(5));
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
            var run = EnterEvent(option, Reward());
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
            var run = EnterEvent(option, Reward());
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
            var run = EnterEvent(trade, Reward());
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
            Assert.That(run.Deck.Count, Is.EqualTo(5));
            Assert.That(run.Health == before - 12, Is.True);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
            Assert.That(run.ShopVisits, Is.Zero);
        }

        [TestCase(12, 0)]
        [TestCase(11, -1)]
        public void FatalTradeChargesHealthWithoutOpeningReward(int startingHealth, int remainingHealth)
        {
            var trade = new EventOption(EventOptionKind.Trade, Array.Empty<string>(), EventRewardKind.Card);
            var run = EnterEvent(trade, Reward(), startingHealth);
            var preview = run.PreviewEventPayment(0).Value;
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(remainingHealth)));
            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(run.Health, Is.EqualTo(new BigInteger(startingHealth)));

            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Health, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Dead));
            Assert.That(run.Deck.Count, Is.EqualTo(5));
            Assert.That(run.EventCardChoices, Is.Empty);
            Assert.That(run.EventModificationChoices, Is.Empty);
            Assert.That(run.PreviewEventPayment(0), Is.Null);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 임시 디버그 키 P: 이벤트 전투는 승리 보상 0, CompleteBattle 뒤 진입 체력으로 복원(T83).
        // 목표 달성(카드 느슨 — DebugWin은 카드를 내지 않아 0장)이면 복원 체력 위에 선택지 보상(작은 체력 10)만 더해지고,
        // 목표 실패(오버킬 — DebugWin은 오버킬이 아님)면 진입 체력 그대로다.
        [TestCase(EventGoalKind.CardsLoose, 10)]
        [TestCase(EventGoalKind.Overkill, 0)]
        public void DebugWinInAnEventBattleRestoresEntryHealthAndAddsOnlyAMetGoalReward(string goal, int healthReward)
        {
            var option = new EventOption(EventOptionKind.Battle, new[] { goal }, EventRewardKind.HealthSmall);
            var run = EnterEvent(option, Reward());
            var entryHealth = run.Health;
            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.DebugWinBattle(), Is.True);
            Assert.That(run.Battle.VictoryReward, Is.EqualTo(BigInteger.Zero), "no normal victory reward in an event battle");
            Assert.That(run.EventBattleRestoreHealth, Is.EqualTo((BigInteger?)entryHealth));
            Assert.That(run.Battle.CardsSubmitted, Is.Zero, "DebugWin does not fake submitted cards (goals use real values)");
            Assert.That(run.Battle.DidOverkill, Is.False, "DebugWin never counts as an overkill");
            Assert.That(run.EventBattleHealthReward, Is.EqualTo(healthReward > 0 ? (BigInteger?)healthReward : null));
            run.CompleteBattle();

            Assert.That(run.LastEventGoalMet, Is.EqualTo(healthReward > 0));
            Assert.That(run.Health, Is.EqualTo(entryHealth + healthReward));
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
        }

        [Test]
        public void DebugWinInAnEventBattleGivesNoRewardAndRestoresTheEntryHealth()
        {
            var option = new EventOption(EventOptionKind.Battle, new[] { EventGoalKind.CardsLoose }, EventRewardKind.Card);
            var run = EnterEvent(option, Reward());
            var before = run.Health;
            Assert.That(run.TryChooseEventOption(0), Is.True);
            run.PlayCard(0); // 카드 값을 한 번 치러 전투 안 체력을 바꿔 둔다(복원 확인용)
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Ongoing));
            run.DebugSetHealth(999);

            Assert.That(run.DebugWinBattle(), Is.True);
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(run.Battle.VictoryReward, Is.EqualTo(BigInteger.Zero), "event battles grant no victory reward");
            Assert.That(run.Battle.PlayerHealth, Is.EqualTo(new BigInteger(999)), "nothing added in battle");
            Assert.That(run.EventBattleRestoreHealth, Is.EqualTo((BigInteger?)before));
            run.CompleteBattle();

            Assert.That(run.Health, Is.EqualTo(before), "restored to the entry health");
            Assert.That(run.Phase, Is.Not.EqualTo(RunPhase.Battle));
        }
#endif

        // 아트 이벤트 화면(ART_BIBLE 6.8): 이벤트 단계·이벤트 전투·보상 단계에서만 이번 진입 순서의 상수 행이 보인다.
        [Test]
        public void CurrentEventBalanceIsTheEntryOrderRowOnlyDuringTheEvent()
        {
            var option = new EventOption(EventOptionKind.Battle, new[] { EventGoalKind.CardsLoose }, EventRewardKind.Card);
            // 챕터(팩) 3을 처음 들어가면 진입 순서는 1 — 행은 Chapter(3)가 아니라 진입 순서(1)로 고른다(T85).
            var run = EnterEvent(option, Reward(), chapter: 3, beforeSelect: before =>
            {
                Assert.That(before.CurrentEventBalance, Is.Null, "before the event");
                Assert.That(before.EventRewardChoiceCount, Is.EqualTo(3));
            });
            Assert.That(run.Chapter, Is.EqualTo(3));
            Assert.That(run.ChapterOrder, Is.EqualTo(1));

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Event));
            Assert.That(run.CurrentEventBalance, Is.Not.Null);
            Assert.That(run.CurrentEventBalance.Chapter, Is.EqualTo(run.ChapterOrder), "entry-order row, not the pack number");
            Assert.That(run.CurrentEventBalance.TradeCost, Is.EqualTo(12));

            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Battle), "event battle");
            Assert.That(run.CurrentEventBalance, Is.Not.Null);
            Assert.That(run.CurrentEventBalance.Chapter, Is.EqualTo(run.ChapterOrder));

            run.PlayCard(0);
            run.PlayCard(0);
            Assert.That(run.CurrentEventBalance, Is.Not.Null, "still the event battle until it is completed");
            run.CompleteBattle();
            Assert.That(run.Phase, Is.EqualTo(RunPhase.EventReward));
            Assert.That(run.CurrentEventBalance, Is.Not.Null);
            Assert.That(run.CurrentEventBalance.Chapter, Is.EqualTo(run.ChapterOrder));
            Assert.That(run.EventCardChoices.Count, Is.EqualTo(run.EventRewardChoiceCount));

            run.ChooseEventCard(0);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
            Assert.That(run.CurrentEventBalance, Is.Null, "after the event");
            Assert.That(run.EventRewardChoiceCount, Is.EqualTo(3));
        }

        [Test]
        public void CurrentEventBalanceIsNullWithoutEventData()
        {
            var combat = new CombatData(new CombatRules(30, 10, 50, 1, 5, 2),
                new EnemyCatalog(Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier => new EnemyDefinition(
                    $"enemy-{tier}", 1, tier, 3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 })), new[] { EnemyTier.Easy }),
                Catalog(), new BattleSetup(new[] { "10000", "10000", "10000", "10000", "10000" }, 4));
            var shop = new ShopSettings(6, 5, 1, 3, 1, 1, new[] { new ShopProduct(52, ShopTier.Medium) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } });
            var dice = Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();
            var run = new RunProgression(combat, shop, dice, seed: 1);
            Assert.That(run.CurrentEventBalance, Is.Null);
            Assert.That(run.EventRewardChoiceCount, Is.Zero);
        }

        // 상점 등급 가격(6)과 같은 가격의 일반 카드(이벤트 보상 후보).
        private static CardDefinition Reward() => Normal("20000", A(1), A(2));

        // 시작 덱은 공격 기본 카드 4장(옛 테스트의 기본 카드 4장과 같은 조건).
        private static CardDefinition[] Catalog() => new[] { C10000(), C10100() };

        // 불변식: 챕터마다 이벤트 노드 3개가 있으니 한 챕터에 뽑는 이벤트가 3개 미만이면 런을 시작할 때 데이터 오류로 막는다.
        [Test]
        public void FewerEventsPerChapterThanEventNodesIsRejectedWhenTheRunIsCreated()
        {
            var trade = new EventOption(EventOptionKind.Trade, Array.Empty<string>(), EventRewardKind.HealthSmall);
            var error = Assert.Throws<ArgumentException>(
                () => EnterEvent(trade, Reward(), eventsPerChapter: 2));
            Assert.That(error.Message, Does.Contain("Events per chapter"));
        }

        // 정상 데이터(챕터당 이벤트 3개): 한 챕터의 이벤트 노드 3개를 모두 열어도 CurrentEvent가 비지 않는다.
        [Test]
        public void EveryEventNodeOfAChapterGetsAnEventWhenThreePerChapterAreConfigured()
        {
            var trade = new EventOption(EventOptionKind.Trade, Array.Empty<string>(), EventRewardKind.HealthSmall);
            var run = EnterEvent(trade, Reward(), startingHealth: 1000);
            int visited = 0;
            var ids = new System.Collections.Generic.HashSet<string>();
            for (int step = 0; step < 300 && visited < ChapterNodes.EventCount; step++)
            {
                switch (run.Phase)
                {
                    case RunPhase.Event:
                        Assert.That(run.CurrentEvent, Is.Not.Null, $"event node {visited + 1} of the chapter");
                        ids.Add(run.CurrentEvent.Id);
                        Assert.That(run.TryChooseEventOption(0), Is.True);
                        visited++;
                        break;
                    case RunPhase.NodeSelect:
                        while (run.CanFlipNode)
                            run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
                        var faceUp = run.AvailableNodes.Where(node => node.IsFaceUp).ToArray();
                        run.SelectNode((faceUp.Any(node => node.Kind == NodeKind.Event)
                            ? faceUp.First(node => node.Kind == NodeKind.Event) : faceUp[0]).Id);
                        break;
                    case RunPhase.BattleReady:
                        run.StartBattle(10);
                        while (run.Battle.Status == BattleStatus.Ongoing)
                            run.PlayCard(0);
                        run.CompleteBattle();
                        break;
                    case RunPhase.ElitePreview:
                        run.ConfirmNodePreview();
                        break;
                    case RunPhase.Shop:
                        run.LeaveShop();
                        break;
                    default:
                        Assert.Fail($"unexpected phase {run.Phase}");
                        break;
                }
            }

            Assert.That(visited, Is.EqualTo(ChapterNodes.EventCount));
            Assert.That(ids.Count, Is.EqualTo(ChapterNodes.EventCount), "three different events in one chapter");
        }

        private static RunProgression EnterEvent(EventOption option, CardDefinition reward, int startingHealth = 30,
            int chapter = 1, Action<RunProgression> beforeSelect = null, int eventsPerChapter = 3)
        {
            var rows = Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier => new EnemyDefinition(
                $"enemy-{tier}", 1, tier, 3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }));
            var combat = new CombatData(new CombatRules(startingHealth, 10, 50, 1, 5, 2),
                new EnemyCatalog(rows, Enumerable.Repeat(EnemyTier.Easy, 5)), // 챕터의 일반 전투 5번
                Catalog(), new BattleSetup(new[] { "10000", "10000", "10000", "10000", "10000" }, 4));
            var rewardCards = new ShopCardSettings(3, 6, 10, new[] { new ShopCardProduct(reward, ShopCardTier.Normal) });
            var shop = new ShopSettings(6, 5, 1, 3, 1, 1, new[] { new ShopProduct(52, ShopTier.Medium) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, rewardCards);
            var events = new EventCatalog(Enumerable.Range(1, 3).Select(index =>
                    new EventDefinition($"fixture-{index}", new[] { option })),
                Enumerable.Range(1, 3).Select(row => new EventChapterBalance(row, 2, 1, 6, 0, 10, 20, 12)), eventsPerChapter, 10, 3);
            var dice = Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();

            for (int seed = 0; seed < 30; seed++)
            {
                var run = new RunProgression(combat, shop, dice, seed, events);
                run.SelectChapter(chapter);
                run.ConfirmNodePreview();
                while (run.CanFlipNode) // 플레이어가 앞면 3장을 뒤집는다(T87)
                    run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
                var selected = run.AvailableNodes.FirstOrDefault(node => node.Kind == NodeKind.Event);
                if (selected.Kind == NodeKind.Event)
                {
                    beforeSelect?.Invoke(run);
                    run.SelectNode(selected.Id);
                    return run;
                }
            }
            throw new InvalidOperationException("No fixture seed showed an available event.");
        }
    }
}
