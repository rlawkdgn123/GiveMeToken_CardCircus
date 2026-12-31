#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Rules.Tests;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Progression;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Project.Tests
{
    // 임시 디버그 키(사용자 지시 2026-12-16)의 코어 쪽: P = BattleState.DebugWin(정상 승리 계산), O = DebugSetHealth.
    public sealed class DebugCheatTests
    {
        private static readonly BigInteger FixtureHealth = 1000;

        [Test]
        public void DebugWinTakesTheNormalVictoryCalculationAndTheNormalFlowContinues()
        {
            var combat = Combat();
            var run = NewRun(combat);
            EnterGeneralBattle(run);
            var health = run.Health;
            run.StartBattle(10);
            var enemy = run.Battle.Enemy;

            Assert.That(run.DebugWinBattle(), Is.True);

            var battle = run.Battle;
            var expected = combat.Rules.VictoryReward(enemy.Manpower, enemy.Manpower, enemy.Manpower, 10);
            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(battle.EnemyManpower, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.DidOverkill, Is.False, "exactly the remaining manpower, no overkill");
            Assert.That(battle.VictoryReward, Is.EqualTo(expected));
            Assert.That(battle.VictoryReward, Is.GreaterThan(BigInteger.Zero));
            Assert.That(battle.PlayerHealth, Is.EqualTo(health + expected));
            Assert.That(run.DebugWinBattle(), Is.False, "only while the battle is ongoing");

            run.CompleteBattle();
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Shop), "the normal flow: a general victory opens the shop");
            Assert.That(run.Health, Is.EqualTo(health + expected));
        }

        [Test]
        public void DebugWinOnTheBossOpensTheBossRewardPhase()
        {
            var run = NewRun(Combat());
            ReachBoss(run);
            Assert.That(run.IsBossNext, Is.True);
            run.StartBattle(10);
            Assert.That(run.Battle.Enemy.Tier, Is.EqualTo(EnemyTier.Boss));

            Assert.That(run.DebugWinBattle(), Is.True);
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            run.CompleteBattle();

            Assert.That(run.Phase, Is.EqualTo(RunPhase.BossReward));
        }

        // 핵심 경우: 디버그 P도 이벤트 복원 규칙을 탄다(T83). 보상 0, CompleteBattle 뒤 진입 체력으로 복원,
        // 목표 달성이면 선택지 체력 보상(작은 보상 10)만 더해진다.
        [TestCase(EventGoalKind.CardsLoose, 10)]
        [TestCase(EventGoalKind.Overkill, 0)]
        public void DebugWinInAnEventBattleRestoresTheEntryHealthAndPaysOnlyAMetGoalReward(string goal, int reward)
        {
            var option = new EventOption(EventOptionKind.Battle, new[] { goal }, EventRewardKind.HealthSmall);
            var run = NewRun(Combat(), option);
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            FlipAll(run);
            run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp && node.Kind == NodeKind.Event).Id);
            var entryHealth = run.Health;

            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Battle), "the event battle is already running");
            run.DebugSetHealth(999); // 전투 안 체력을 크게 바꿔 두어도 복원돼야 한다
            Assert.That(run.DebugWinBattle(), Is.True);
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(run.Battle.VictoryReward, Is.EqualTo(BigInteger.Zero), "no normal victory reward in an event battle");
            Assert.That(run.Battle.PlayerHealth, Is.EqualTo(new BigInteger(999)), "nothing is added in the battle");
            // 이벤트 목표는 위조하지 않는다: 실제 제출 수·받은 피해 그대로, 오버킬 없음.
            Assert.That(run.Battle.CardsSubmitted, Is.Zero, "DebugWin does not fake submitted cards");
            Assert.That(run.Battle.IncomingDamage, Is.EqualTo(BigInteger.Zero), "DebugWin does not fake damage taken");
            Assert.That(run.Battle.DidOverkill, Is.False, "DebugWin never counts as an overkill");
            run.CompleteBattle();

            Assert.That(run.Health, Is.EqualTo(entryHealth + reward));
            Assert.That(run.LastEventGoalMet, Is.EqualTo(reward > 0));
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
        }

        // 목표를 위조하지 않는다는 쪽의 반대 확인: 실제로 낸 카드 수와 받은 피해는 그대로 세어진다.
        [Test]
        public void DebugWinKeepsTheRealSubmittedCardsAndDamageTakenForEventGoals()
        {
            var option = new EventOption(EventOptionKind.Battle,
                new[] { EventGoalKind.CardsTight, EventGoalKind.Overkill }, EventRewardKind.HealthSmall);
            var run = NewRun(Combat(), option);
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            FlipAll(run);
            run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp && node.Kind == NodeKind.Event).Id);
            Assert.That(run.TryChooseEventOption(0), Is.True);

            run.PlayCard(0); // 실제로 한 장: 적 카운트 1이라 적이 한 번 공격한다
            var realCards = run.Battle.CardsSubmitted;
            var realDamage = run.Battle.IncomingDamage;
            Assert.That(realCards, Is.EqualTo(1));
            Assert.That(run.DebugWinBattle(), Is.True);

            Assert.That(run.Battle.CardsSubmitted, Is.EqualTo(realCards), "no faked submissions");
            Assert.That(run.Battle.IncomingDamage, Is.EqualTo(realDamage), "no faked damage");
            var goals = run.CurrentEventBattleGoals;
            Assert.That(goals.Single(goal => goal.Kind == EventGoalKind.CardsTight).Current, Is.EqualTo((BigInteger?)realCards));
            Assert.That(goals.Single(goal => goal.Kind == EventGoalKind.Overkill).Status, Is.EqualTo(EventGoalStatus.Failed),
                "no overkill from a debug win, so an overkill goal fails");
            run.CompleteBattle();
            Assert.That(run.LastEventGoalMet, Is.False, "the overkill goal was not met");
        }

        [Test]
        public void DebugWinDoesNothingOutsideAnOngoingBattle()
        {
            var run = NewRun(Combat());
            Assert.That(run.DebugWinBattle(), Is.False, "chapter select");
            EnterGeneralBattle(run);
            Assert.That(run.DebugWinBattle(), Is.False, "battle ready, not started");
        }

        [Test]
        public void DebugSetHealthChangesTheBattleHealthInsideABattleAndTheRunHealthOutside()
        {
            var run = NewRun(Combat());
            EnterGeneralBattle(run);
            run.StartBattle(10);

            run.DebugSetHealth(999);
            Assert.That(run.Battle.PlayerHealth, Is.EqualTo(new BigInteger(999)));
            Assert.That(run.Health, Is.EqualTo(new BigInteger(999)));

            run.DebugWinBattle();
            run.CompleteBattle(); // 상점: 전투 밖 체력(= 전투가 끝날 때 체력)
            var shopHealth = run.Health;
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Shop));
            Assert.That(shopHealth, Is.GreaterThanOrEqualTo(new BigInteger(999)));

            run.DebugSetHealth(999);
            Assert.That(run.Health, Is.EqualTo(new BigInteger(999)));
            run.DebugSetHealth(5);
            Assert.That(run.Health, Is.EqualTo(new BigInteger(5)), "lowering works too");
            run.DebugSetHealth(999);
            Assert.That(run.Health, Is.EqualTo(new BigInteger(999)));

            Assert.Throws<ArgumentOutOfRangeException>(() => run.DebugSetHealth(0));
        }

        // ───────────────────────── 고정 데이터 ─────────────────────────

        private static CombatData Combat()
        {
            var rows = Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier => new EnemyDefinition(
                $"enemy-{tier}", 1, tier, 3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }));
            return new CombatData(new CombatRules((int)FixtureHealth, 10, 50, 1, 5, 2),
                new EnemyCatalog(rows, Enumerable.Repeat(EnemyTier.Easy, 5)), // 챕터의 일반 전투 5번
                new[] { TestCards.C10000(), TestCards.C10100() },
                new BattleSetup(new[] { "10000", "10000", "10000", "10100", "10100" }, 4));
        }

        // eventOption을 주면 모든 이벤트가 그 선택지 하나인 이벤트 데이터를 단다(챕터 행 1~3 같은 값, 작은 체력 보상 10).
        private static RunProgression NewRun(CombatData combat, EventOption eventOption = null)
        {
            var shop = new ShopSettings(6, 5, 1, 3, 1, 1, new[] { new ShopProduct(52, ShopTier.Medium) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } });
            var dice = Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();
            if (eventOption == null)
                return new RunProgression(combat, shop, dice, seed: 7);

            var events = new EventCatalog(Enumerable.Range(1, 3).Select(index =>
                    new EventDefinition($"debug-event-{index}", new[] { eventOption })),
                Enumerable.Range(1, 3).Select(row => new EventChapterBalance(row, 2, 1, 6, 0, 10, 20, 12)), 3, 10, 3);
            // 이벤트 노드가 앞면 3장 안에 나올 때까지 시드를 바꾼다.
            for (int seed = 0; seed < 30; seed++)
            {
                var run = new RunProgression(combat, shop, dice, seed, events);
                run.SelectChapter(1);
                run.ConfirmNodePreview();
                FlipAll(run);
                if (run.AvailableNodes.Any(node => node.IsFaceUp && node.Kind == NodeKind.Event))
                    return new RunProgression(combat, shop, dice, seed, events);
            }

            throw new InvalidOperationException("No fixture seed showed an available event.");
        }

        private static void FlipAll(RunProgression run)
        {
            while (run.CanFlipNode)
                run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
        }

        private static void EnterGeneralBattle(RunProgression run)
        {
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            FlipAll(run);
            run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp && node.Kind == NodeKind.GeneralBattle).Id);
        }

        // 챕터 1을 이벤트·일반·엘리트를 다 치르며 보스 차례(BattleReady·보스)까지 진행한다.
        private static void ReachBoss(RunProgression run)
        {
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            for (int step = 0; step < 60 && !run.IsBossNext; step++)
            {
                switch (run.Phase)
                {
                    case RunPhase.NodeSelect:
                        FlipAll(run);
                        var kind = run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp).Id);
                        if (kind == NodeKind.Event)
                            run.CompleteUnconfiguredEvent();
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
                        Assert.Fail($"unexpected phase {run.Phase} on the way to the boss");
                        break;
                }
            }
        }
    }
}
#endif
