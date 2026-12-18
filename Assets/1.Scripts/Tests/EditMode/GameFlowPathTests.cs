using System;
using System.Collections.Generic;
using System.Linq;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Progression;
using Game.Core.Shop;
using Game.Presentation.Flow;
using NUnit.Framework;

namespace Game.Project.Tests
{
    // 감사 3/3: 흐름 전체 경로. 실제 RunProgression과 GameFlow의 순수 결정(SceneFor·AutoStepFor)만으로 화면 동작을 흉내 내
    // 한 런의 씬 순서를 기록·단언한다. Unity·씬·Resources 없이 돈다(고정 데이터).
    public sealed class GameFlowPathTests
    {
        private const int Leverage = 20;

        [Test]
        public void OneRunVisitsTheScenesInFlowOrderFromTitleToTheSecondChapterSelect()
        {
            var sim = new FlowSim(Combat(health: 1000), pickChapter: pack => pack.Last());
            sim.Run();

            Console.WriteLine("scene order: " + string.Join(" > ", sim.Visits.Select(visit => visit.Scene)));
            var scenes = sim.Visits.Select(visit => visit.Scene).ToList();

            // 타이틀 → 챕터 선택·노드 → 일반 전투 → 상점 → 노드 복귀(1장 보충) → 이벤트 → 이벤트 전투 → 이벤트 보상 → 노드 복귀
            Assert.That(scenes.Take(9), Is.EqualTo(new[]
            {
                GameFlow.TitleScene, GameFlow.ChapterNodeScene, GameFlow.BattleScene, GameFlow.ShopScene,
                GameFlow.ChapterNodeScene, GameFlow.EventScene, GameFlow.BattleScene, GameFlow.EventScene,
                GameFlow.ChapterNodeScene
            }));
            Assert.That(sim.Visits[2].Phase, Is.EqualTo(RunPhase.BattleReady), "general battle");
            Assert.That(sim.Visits[5].Phase, Is.EqualTo(RunPhase.Event));
            Assert.That(sim.Visits[6].Phase, Is.EqualTo(RunPhase.Battle), "the event battle was started by the event choice");
            Assert.That(sim.Visits[7].Phase, Is.EqualTo(RunPhase.EventReward));
            Assert.That(sim.Visits[4].PendingFlips, Is.EqualTo(1), "back to the nodes: one card to turn up (T87)");
            Assert.That(sim.Visits[8].PendingFlips, Is.EqualTo(1));

            // 엘리트 공개(일반 전투 3번 직후): 전투 → 챕터 노드(공개) → 상점
            int elite = sim.Visits.FindIndex(visit => visit.Phase == RunPhase.ElitePreview);
            Assert.That(elite, Is.GreaterThan(0));
            Assert.That(sim.Visits[elite].Scene, Is.EqualTo(GameFlow.ChapterNodeScene));
            Assert.That(sim.Visits[elite - 1].Scene, Is.EqualTo(GameFlow.BattleScene));
            Assert.That(sim.Visits[elite + 1].Scene, Is.EqualTo(GameFlow.ShopScene));
            Assert.That(sim.Visits.Count(visit => visit.Phase == RunPhase.ElitePreview), Is.EqualTo(1));

            // 보스 차례: 챕터 노드(보스 카드 확대 → 진입 확인)가 먼저, 그다음 전투, 보스 보상, 챕터 선택(2번째 진입)
            var bossVisits = sim.Visits.Where(visit => visit.BossNext).ToArray();
            Assert.That(bossVisits.Select(visit => visit.Scene),
                Is.EqualTo(new[] { GameFlow.ChapterNodeScene, GameFlow.BattleScene }));
            int bossShow = sim.Visits.IndexOf(bossVisits[0]);
            Assert.That(sim.Visits.Skip(bossShow).Select(visit => visit.Scene).Take(4), Is.EqualTo(new[]
            {
                GameFlow.ChapterNodeScene, GameFlow.BattleScene, GameFlow.BossRewardScene, GameFlow.ChapterNodeScene
            }));
            Assert.That(sim.Visits[bossShow + 3].Phase, Is.EqualTo(RunPhase.ChapterSelect));
            Assert.That(sim.Visits.Last().Scene, Is.EqualTo(GameFlow.ChapterNodeScene));

            // 한 챕터에 일반 5·이벤트 3·엘리트 1: 전투 씬은 (일반 5 + 엘리트 1 + 이벤트 전투 3 + 보스 1) = 10번
            Assert.That(scenes.Count(scene => scene == GameFlow.BattleScene), Is.EqualTo(10));
            Assert.That(scenes.Count(scene => scene == GameFlow.ShopScene), Is.EqualTo(6), "general 5 + elite 1");

            Assert.That(sim.Progression.ClearedChapters.Count, Is.EqualTo(1));
            Assert.That(sim.Progression.Phase, Is.EqualTo(RunPhase.NodePreview), "second entry: another pack chosen");
            Assert.That(sim.Progression.ChapterOrder, Is.EqualTo(2));
            Assert.That(sim.Progression.Chapter, Is.Not.EqualTo(sim.Progression.ClearedChapters[0]), "a different pack");
        }

        [Test]
        public void DyingInABattleEndsAtTheTitle()
        {
            var sim = new FlowSim(Combat(health: 2), pickChapter: pack => pack.First(), dieInFirstBattle: true);
            sim.Run();

            Assert.That(sim.Visits.Select(visit => visit.Scene), Is.EqualTo(new[]
            {
                GameFlow.TitleScene, GameFlow.ChapterNodeScene, GameFlow.BattleScene, GameFlow.TitleScene
            }));
            Assert.That(sim.Progression.Phase, Is.EqualTo(RunPhase.Dead));
        }

        // 화면 동작을 흉내 내는 작은 하네스. GameFlow.Continue와 같은 순서로 씬을 정하고(SceneFor·보스 표시 상태),
        // 각 씬의 화면이 하는 코어 명령(고르기·전투·상점 나가기)을 대신 부른다. Event·BossReward 씬이 있다고 본다.
        private sealed class FlowSim
        {
            public sealed class Visit
            {
                public string Scene;
                public RunPhase Phase;
                public bool BossNext;
                public int PendingFlips;
                public int ChapterOrder;
            }

            private readonly Func<IReadOnlyList<int>, int> pickChapter;
            private readonly bool dieInFirstBattle;
            private bool bossShown;
            private bool done;
            private int nodeVisits;

            public RunProgression Progression { get; }
            public List<Visit> Visits { get; } = new List<Visit>();

            public FlowSim(CombatData combat, Func<IReadOnlyList<int>, int> pickChapter, bool dieInFirstBattle = false)
            {
                this.pickChapter = pickChapter;
                this.dieInFirstBattle = dieInFirstBattle;
                Progression = NewRun(combat);
            }

            public void Run()
            {
                Visits.Add(new Visit { Scene = GameFlow.TitleScene }); // 타이틀 → 새 게임
                for (int guard = 0; guard < 400 && !done; guard++)
                    Continue();
                Assert.That(done, Is.True, "the flow ran away");
            }

            // GameFlow.Continue: 화면이 없는 단계 건너뛰기(여기서는 없음) → 씬 결정 → 그 씬의 화면 동작
            private void Continue()
            {
                var run = Progression;
                Assert.That(GameFlow.AutoStepFor(run.Phase, true, true), Is.EqualTo(AutoStep.None));
                bool bossNext = run.IsBossNext;
                string scene = GameFlow.SceneFor(run.Phase, bossNext, bossShown);
                if (scene == GameFlow.TitleScene)
                {
                    Visits.Add(new Visit { Scene = scene, Phase = run.Phase });
                    done = true;
                    return;
                }

                if (bossNext && scene == GameFlow.ChapterNodeScene)
                    bossShown = true;
                Visits.Add(new Visit
                {
                    Scene = scene, Phase = run.Phase, BossNext = bossNext, PendingFlips = run.PendingNodeFlips,
                    ChapterOrder = run.ChapterOrder
                });

                switch (scene)
                {
                    case GameFlow.ChapterNodeScene: ChapterNodeScreen(); break;
                    case GameFlow.BattleScene: BattleScreen(); break;
                    case GameFlow.ShopScene: run.LeaveShop(); break;
                    case GameFlow.EventScene: EventScreen(); break;
                    case GameFlow.BossRewardScene: run.ContinueBossReward(); break;
                    default: throw new InvalidOperationException($"No screen for {scene}.");
                }
            }

            // 챕터·노드 씬: 같은 씬 안에서 챕터 선택 → 미리보기 → 노드 고르기까지, 엘리트 공개는 확정, 보스는 진입 확인.
            private void ChapterNodeScreen()
            {
                var run = Progression;
                if (run.Phase == RunPhase.ChapterSelect)
                {
                    if (run.NextChapterOrder == 2)
                    {
                        run.SelectChapter(pickChapter(run.AvailableChapters)); // 두 번째 진입: 다른 팩을 골랐다
                        done = true;
                        return;
                    }

                    run.SelectChapter(pickChapter(run.AvailableChapters));
                }

                if (run.Phase == RunPhase.NodePreview || run.Phase == RunPhase.ElitePreview)
                    run.ConfirmNodePreview(); // 엘리트 공개 확정이면 코어가 상점 단계로 보낸다
                if (run.Phase == RunPhase.NodeSelect)
                {
                    while (run.CanFlipNode)
                        run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
                    run.SelectNode(PickNode(run).Id);
                }
                // BattleReady·보스: 보스 카드 확대 → 진입 확인(코어 명령 없음)
            }

            private NodeCardView PickNode(RunProgression run)
            {
                var faceUp = run.AvailableNodes.Where(node => node.IsFaceUp).ToArray();
                NodeKind? wanted = nodeVisits == 0 ? NodeKind.GeneralBattle : nodeVisits == 1 ? NodeKind.Event : (NodeKind?)null;
                nodeVisits++;
                if (wanted.HasValue)
                {
                    foreach (var node in faceUp)
                        if (node.Kind == wanted.Value) return node;
                }

                return faceUp[0];
            }

            private void BattleScreen()
            {
                var run = Progression;
                if (run.Phase == RunPhase.BattleReady)
                {
                    bossShown = false;
                    run.StartBattle(Leverage); // 레버리지 고르기 화면이 생기기 전: 테스트에서 직접 고른다
                }

                if (dieInFirstBattle)
                {
                    run.PlayCard(0); // 카드 값이 남은 체력보다 커서 쓰러진다
                    Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Dead));
                }
                else
                {
                    while (run.Battle.Status == BattleStatus.Ongoing)
                        run.PlayCard(0);
                    Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
                }

                run.CompleteBattle();
            }

            private void EventScreen()
            {
                var run = Progression;
                if (run.Phase == RunPhase.Event)
                {
                    int battle = run.CurrentEvent.Options.ToList().FindIndex(option => option.Kind == EventOptionKind.Battle);
                    Assert.That(run.TryChooseEventOption(battle), Is.True);
                }
                else
                {
                    run.ChooseEventCard(0);
                }
            }
        }

        // ───────────────────────── 고정 데이터 ─────────────────────────

        private static CombatData Combat(int health)
        {
            var rows = new List<EnemyDefinition>();
            for (int order = 1; order <= 3; order++)
            {
                foreach (EnemyTier tier in new[] { EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Hard, EnemyTier.Elite })
                    rows.Add(Enemy($"{tier}-{order}", order, tier));
                for (int boss = 1; boss <= 3; boss++)
                    rows.Add(Enemy($"boss-{boss}-order-{order}", order, EnemyTier.Boss, boss));
            }

            return new CombatData(new CombatRules(health, 10, 50, 1, 5, 2),
                new EnemyCatalog(rows, Enumerable.Repeat(EnemyTier.Easy, 5)), // 챕터의 일반 전투 5번
                Basic(), new BattleSetup(new[] { "10000", "10000", "10000", "10000", "10000" }, 4));
        }

        private static CardDefinition[] Basic() => new[]
        {
            new CardDefinition("10000", CardTier.Basic, 3, null, false, new[] { new CardDie(1, CardDieKind.Attack) })
        };

        private static EnemyDefinition Enemy(string id, int order, EnemyTier tier, int bossOf = 0) =>
            new EnemyDefinition(id, order, tier, 3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }, bossOf: bossOf);

        private static RunProgression NewRun(CombatData combat)
        {
            var reward = new CardDefinition("10001", CardTier.Normal, 3, 6, true,
                new[] { new CardDie(1, CardDieKind.Attack) });
            var rewardCards = new ShopCardSettings(3, 6, 10, new[] { new ShopCardProduct(reward, ShopCardTier.Normal) });
            var shop = new ShopSettings(6, 5, 1, 3, 1, 1, new[] { new ShopProduct(52, ShopTier.Medium) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } }, rewardCards);
            var option = new EventOption(EventOptionKind.Battle, new[] { EventGoalKind.CardsLoose }, EventRewardKind.Card);
            var events = new EventCatalog(Enumerable.Range(1, 3).Select(index =>
                    new EventDefinition($"flow-event-{index}", new[] { option })),
                Enumerable.Range(1, 3).Select(row => new EventChapterBalance(row, 2, 1, 6, 0, 10, 20, 12)), 3, 10, 3);
            var dice = Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();
            return new RunProgression(combat, shop, dice, seed: 41, events);
        }
    }
}
