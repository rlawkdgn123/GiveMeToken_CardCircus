using System;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Progression;
using Game.Core.Shop;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    public sealed class RunProgressionTests
    {
        [Test]
        public void DeckDisplayUsesRunCatalogByIdAndFallsBackToBasicRank()
        {
            var combat = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            var run = new RunProgression(combat, shop, StrongDice(), seed: 41);

            var strong = shop.Cards.Products.First(p => p.Tier == ShopCardTier.Strong).Card;
            var normal = shop.Cards.Products.First(p => p.Tier == ShopCardTier.Normal).Card;
            Assert.That(run.GetCardGrade(strong.Id), Is.EqualTo(CardGrade.Strong));
            Assert.That(run.GetCardGrade(normal.Id), Is.EqualTo(CardGrade.Normal));
            Assert.That(run.GetCardGrade("10000"), Is.EqualTo(CardGrade.Basic));
            Assert.That(run.GetCardGrade("unlisted"), Is.EqualTo(CardGrade.Basic));
            Assert.That(run.CardGradeRank(Normal(strong.Id, A(1))), Is.Zero);
            Assert.That(run.CardGradeRank(normal), Is.EqualTo(1));
            Assert.That(run.CardGradeRank(combat.GetCard("10000")), Is.EqualTo(2));
            Assert.That(run.CardGradeRank(Normal("unlisted", A(1))), Is.EqualTo(2));
            Assert.That(run.MinimumDeckSize, Is.EqualTo(shop.CardRemoval.MinimumDeckSize));
        }

        // N39·T85·T86: 챕터 순서 자유. 적·이벤트는 진입 순서 행, 보스는 「팩 보스 × 진입 순서」 행.
        [Test]
        public void ThreeChaptersInFreeOrderCarryResourcesUseEntryOrderRowsAndOpenSixShopsEach()
        {
            var combat = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            var run = new RunProgression(combat, shop, StrongDice(), seed: 41);
            var generalOrder = new[] { EnemyTier.Easy, EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Medium, EnemyTier.Hard };
            var picks = new[] { 2, 3, 1 };

            for (int order = 1; order <= 3; order++)
            {
                int chapter = picks[order - 1];
                var remaining = new[] { 1, 2, 3 }.Except(picks.Take(order - 1)).ToArray();
                Assert.That(run.AvailableChapters, Is.EqualTo(remaining));
                Assert.That(run.ClearedChapters, Is.EqualTo(picks.Take(order - 1)));
                Assert.That(run.NextChapterOrder, Is.EqualTo(order));
                foreach (int pack in remaining)
                    Assert.That(run.PreviewBoss(pack), Is.SameAs(combat.Enemies.GetBoss(pack, order)));
                foreach (int cleared in picks.Take(order - 1))
                    Assert.Throws<InvalidOperationException>(() => run.SelectChapter(cleared));
                BigInteger startingHealth = run.Health;
                var startingDeck = run.Deck.ToArray();
                var startingDice = run.Dice.ToArray();
                int startingStacks = run.RerollStacks;
                run.SelectChapter(chapter);

                Assert.That(run.Chapter, Is.EqualTo(chapter));
                Assert.That(run.ChapterOrder, Is.EqualTo(order));
                Assert.That(run.AvailableChapters, Is.Empty);
                Assert.That(run.Health, Is.EqualTo(startingHealth));
                Assert.That(run.Deck, Is.EqualTo(startingDeck));
                Assert.That(run.Dice, Is.EqualTo(startingDice));
                Assert.That(run.RerollStacks, Is.EqualTo(startingStacks));
                Assert.That(run.NodePreview.Count(kind => kind == NodeKind.GeneralBattle), Is.EqualTo(5));
                Assert.That(run.NodePreview.Count(kind => kind == NodeKind.Event), Is.EqualTo(3));
                run.ConfirmNodePreview();
                Assert.That(run.AvailableNodes.Count, Is.EqualTo(8));
                Assert.That(run.AvailableNodes.Any(node => node.IsFaceUp), Is.False, "all eight face down (T87)");
                Assert.That(run.PendingNodeFlips, Is.EqualTo(3));
                Assert.Throws<InvalidOperationException>(() => run.SelectNode(run.AvailableNodes[0].Id));

                int shopsBefore = run.ShopVisits;
                for (int visited = 0; visited < 9; visited++)
                {
                    Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
                    Assert.That(run.IsBossNext, Is.False, "boss is next only right before the boss battle");
                    Assert.That(run.IsElitePreviewPending, Is.False);
                    FlipPending(run);
                    Assert.That(run.CanFlipNode, Is.False);
                    var kind = run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp).Id);
                    if (kind == NodeKind.Event)
                    {
                        int earlierShops = run.ShopVisits;
                        BigInteger earlierHealth = run.Health;
                        run.CompleteUnconfiguredEvent();
                        Assert.That(run.ShopVisits, Is.EqualTo(earlierShops));
                        Assert.That(run.Health, Is.EqualTo(earlierHealth));
                        continue;
                    }

                    int completedGenerals = run.CompletedGeneralBattles;
                    EnemyTier expected = kind == NodeKind.Elite ? EnemyTier.Elite : generalOrder[completedGenerals];
                    Assert.That(run.PendingEnemy.Tier, Is.EqualTo(expected));
                    Assert.That(run.PendingEnemy, Is.SameAs(kind == NodeKind.Elite
                        ? combat.Enemies.GetElite(chapter, order)
                        : combat.Enemies.GetForGeneralBattle(chapter, order, completedGenerals)), "pack × entry-order row (N40-LIVE)");
                    Assert.That(run.PendingEnemy.Pack == 0 || run.PendingEnemy.Pack == chapter, Is.True, "a pack row belongs to the chosen pack");
                    Assert.That(run.IsBossNext, Is.False);
                    Assert.That(run.IsElitePreviewPending, Is.False);
                    WinBattle(run, "10000");
                    BigInteger victoryHealth = run.Health;
                    run.CompleteBattle();

                    bool elitePreview = kind == NodeKind.GeneralBattle && completedGenerals == 2;
                    Assert.That(run.IsElitePreviewPending, Is.EqualTo(elitePreview), "elite is shown right after the third general battle (T88)");
                    Assert.That(run.IsBossNext, Is.False);
                    if (elitePreview)
                    {
                        Assert.That(run.Phase, Is.EqualTo(RunPhase.ElitePreview));
                        Assert.That(run.NodePreview, Is.EqualTo(new[] { NodeKind.Elite }));
                        run.ConfirmNodePreview();
                    }

                    Assert.That(run.Phase, Is.EqualTo(RunPhase.Shop));
                    Assert.That(run.IsElitePreviewPending, Is.False);
                    Assert.That(run.Health, Is.EqualTo(victoryHealth));
                    Assert.That(run.ModificationOffers.Count, Is.EqualTo(6));
                    Assert.That(run.NextRerollCost, Is.EqualTo(new BigInteger(shop.RerollPriceStep)));
                    if (run.ShopVisits == 1)
                    {
                        Assert.That(run.TryReroll(out BigInteger afterReroll), Is.True);
                        Assert.That(afterReroll, Is.EqualTo(victoryHealth - shop.RerollPriceStep));
                        Assert.That(run.TryPurchaseCard(run.CardOffers[0], out var cardPurchase), Is.True);
                        Assert.That(run.Health, Is.EqualTo(afterReroll - cardPurchase.Cost));
                        var option = run.GetModificationOptions().First(offer => offer.TargetIndex > 0);
                        Assert.That(run.TryPurchaseModification(option, out var modification), Is.True);
                        Assert.That(run.Dice[option.TargetIndex], Is.SameAs(modification.After));
                        Assert.That(run.Health, Is.EqualTo(cardPurchase.RemainingBalance - modification.Cost));
                    }
                    run.LeaveShop();
                }

                Assert.That(run.ShopVisits - shopsBefore, Is.EqualTo(6));
                Assert.That(run.CompletedGeneralBattles, Is.EqualTo(5));
                Assert.That(run.Phase, Is.EqualTo(RunPhase.BattleReady));
                Assert.That(run.PendingEnemy, Is.SameAs(combat.Enemies.GetBoss(chapter, order)), "boss row by entry order (T86)");
                Assert.That(run.IsBossNext, Is.True);
                Assert.That(run.IsElitePreviewPending, Is.False);
                var winningHit = WinBattle(run, "10000");
                Assert.That(run.IsBossNext, Is.False, "the boss battle has started");
                BigInteger bossEndHealth = run.Health;
                int bossEndStacks = run.RerollStacks;
                run.CompleteBattle();

                Assert.That(run.Phase, Is.EqualTo(RunPhase.BossReward));
                Assert.That(run.IsBossNext, Is.False);
                Assert.That(run.ShopVisits, Is.EqualTo(order * 6));
                Assert.That(run.ModificationOffers, Is.Empty);
                Assert.That(run.LastBossHealthReward, Is.EqualTo(winningHit.VictoryReward));
                Assert.That(run.Health, Is.EqualTo(bossEndHealth));
                Assert.That(run.BaseCardFaceBonus, Is.EqualTo(new BigInteger(order * 2)));
                Assert.That(run.RerollStacks, Is.EqualTo(bossEndStacks + 20));
                Assert.That(run.InnovationChoices, Is.Empty);
                run.ContinueBossReward();
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Cleared));
            Assert.That(run.ClearedChapters, Is.EqualTo(picks));
            Assert.That(run.AvailableChapters, Is.Empty);
            Assert.That(run.ShopVisits, Is.EqualTo(18));
        }

        [Test]
        public void FatalShopPaymentEndsTheRunAndKeepsTheQuotedNegativeHealth()
        {
            var combat = CombatDataLoader.LoadDefault();
            const int rerollCost = 1000;
            var shop = new ShopSettings(6, 5, 1, rerollCost, 0, 0,
                new[] { new ShopProduct(1, ShopTier.Low) }, new[] { 2, 4, 6, 8, 6 },
                new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } });
            var run = new RunProgression(combat, shop, StrongDice(), seed: 41);
            Assert.That(run.PreviewReroll(), Is.Null);
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            while (true)
            {
                FlipPending(run);
                var battleNode = run.AvailableNodes.FirstOrDefault(node => node.Kind == NodeKind.GeneralBattle);
                if (battleNode.Kind == NodeKind.GeneralBattle)
                {
                    run.SelectNode(battleNode.Id);
                    break;
                }
                run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp).Id);
                run.CompleteUnconfiguredEvent();
            }
            WinBattle(run, "10000");
            run.CompleteBattle();

            var health = run.Health;
            var preview = run.PreviewReroll().Value;
            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(health - rerollCost));
            Assert.That(run.Health, Is.EqualTo(health));

            Assert.That(run.TryReroll(out var remainingHealth), Is.True);
            Assert.That(remainingHealth, Is.EqualTo(preview.HealthAfterPayment));
            Assert.That(run.Health, Is.EqualTo(remainingHealth));
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Dead));
            Assert.That(run.ModificationOffers, Is.Empty);
            Assert.That(run.PreviewReroll(), Is.Null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EventVictoryRestoresPrebattleHealthAndRewardsOnlyIfTheGoalWasMet(bool meetGoal)
        {
            var combat = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            var catalog = new EventCatalog(Enumerable.Range(1, 3).Select(index => new EventDefinition($"test-{index}",
                    new[] { new EventOption(EventOptionKind.Battle, new[] { EventGoalKind.CardsTight }, EventRewardKind.HealthSmall) })),
                new[] { new EventChapterBalance(1, 2, meetGoal ? 1 : 0, 2, 0, 10, 20, 12) }, 3, 10, 3);
            var run = new RunProgression(combat, shop, StrongDice(), seed: 71, events: catalog);
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            while (run.Phase == RunPhase.NodeSelect)
            {
                FlipPending(run);
                var card = run.AvailableNodes.FirstOrDefault(node => node.Kind == NodeKind.Event);
                if (card.Kind != NodeKind.Event)
                    card = run.AvailableNodes.First(node => node.IsFaceUp);
                if (run.SelectNode(card.Id) == NodeKind.Event)
                    break;

                WinBattle(run, "10000");
                run.CompleteBattle();
                if (run.Phase == RunPhase.ElitePreview)
                    run.ConfirmNodePreview();
                run.LeaveShop();
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Event));
            BigInteger eventStartHealth = run.Health;
            int shopVisits = run.ShopVisits;
            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Battle.Enemy, Is.SameAs(combat.Enemies.GetEventBattle(run.Chapter, run.ChapterOrder)), "event battle = the pack and entry order medium row");
            Assert.That(run.Battle.LeverageTenths, Is.EqualTo(10));
            Assert.That(run.PlayCard(0).Status, Is.EqualTo(BattleStatus.Won));
            run.CompleteBattle();

            Assert.That(run.LastEventGoalMet, Is.EqualTo(meetGoal));
            Assert.That(run.Health, Is.EqualTo(eventStartHealth + (meetGoal ? 10 : 0)));
            Assert.That(run.ShopVisits, Is.EqualTo(shopVisits));
            Assert.That(run.ModificationOffers, Is.Empty);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
        }

        [TestCase("encore")]
        [TestCase("rest")]
        [TestCase("training")]
        [TestCase("net")]
        [TestCase("trapeze")]
        public void BossOffersApplyChosenTrialInnovationOnceAndExcludeItNextTime(string id)
        {
            var pool = RunProgression.TrialInnovations();
            var wanted = pool.Single(item => item.Id == id);
            // 첫 보상에 원하는 후보가 반드시 나오도록 나머지 둘은 두 번째 보스부터 연다.
            var others = pool.Where(item => item.Id != id).ToArray();
            var available = new[] { others[0], wanted, others[1] }.Concat(others.Skip(2).Select(item =>
                new InnovationDefinition(item.Id, item.Name, item.Description, item.Kind, item.Parameters, 2)));
            var run = new RunProgression(CombatDataLoader.LoadDefault(), SimulationDataLoader.LoadDefault().Settings.Shop,
                StrongDice(), 41, innovations: available);
            for (int chapter = 1; chapter <= 2; chapter++)
            {
                run.SelectChapter(chapter);
                run.ConfirmNodePreview();
                while (!run.IsBossNext)
                {
                    FlipPending(run);
                    if (run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp).Id) == NodeKind.Event)
                    {
                        run.CompleteUnconfiguredEvent();
                        continue;
                    }

                    int stacks = run.RerollStacks;
                    WinBattle(run, "10000");
                    Assert.That(run.RerollStacks, Is.EqualTo(stacks + (chapter == 2 && id == "encore" ? 1 : 0)));
                    run.CompleteBattle();
                    if (run.IsElitePreviewPending) run.ConfirmNodePreview();
                    var health = run.Health;
                    run.LeaveShop();
                    Assert.That(run.Health, Is.EqualTo(health + (chapter == 2 && id == "rest" ? 2 : 0)));
                }
                WinBattle(run, "10000");
                run.CompleteBattle();
                Assert.That(run.InnovationChoices.Select(item => item.Id).Distinct().Count(), Is.EqualTo(3));
                Assert.Throws<InvalidOperationException>(() => run.ContinueBossReward());
                if (chapter == 2)
                {
                    Assert.Throws<ArgumentException>(() => run.ChooseInnovation(id));
                    Assert.That(run.OwnedInnovations.Single(), Is.SameAs(wanted));
                    break;
                }
                var before = run.Dice.ToArray();
                var bonus = run.BaseCardFaceBonus;
                run.ChooseInnovation(id);
                Assert.That(run.Phase, Is.EqualTo(RunPhase.ChapterSelect));
                Assert.Throws<InvalidOperationException>(() => run.ChooseInnovation(id));
                Assert.That(run.BaseCardFaceBonus, Is.EqualTo(bonus + (id == "training" ? 1 : 0)));
                for (int i = 0; i < before.Length; i++)
                {
                    var expected = before[i].Faces.ToArray();
                    if (id == "net") expected[0] += 2;
                    if (id == "trapeze") expected[5]++;
                    Assert.That(run.Dice[i].Faces, Is.EqualTo(expected.OrderBy(face => face)));
                }
            }
        }

        // 플레이어가 뒷면 카드를 앞에서부터 골라 앞면 3장(T87)을 채운다.
        private static void FlipPending(RunProgression run)
        {
            while (run.CanFlipNode)
                run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
        }

        private static int HandIndex(System.Collections.Generic.IReadOnlyList<BattleCard> hand, Func<BattleCard, bool> match)
        {
            for (int index = 0; index < hand.Count; index++)
            {
                if (match(hand[index]))
                    return index;
            }

            return -1;
        }

        private static BattleActionResult WinBattle(RunProgression run, string baseCardId)
        {
            BigInteger health = run.Health;
            run.StartBattle(10);
            Assert.That(run.Battle.PlayerHealth, Is.EqualTo(health));
            // 상점에서 카드를 사서 덱이 6장을 넘으면 시작 손패 4장에 기본 카드가 없을 수 있다(7장 덱에서 약 2.8 %, 합법). 전투 난수는 런 전체가 하나라
            // 적 덱을 섞는 것만으로도 이후 전투의 손패가 바뀐다. 그래서 기본 카드가 있으면 그것을, 없으면 공격 주사위가 있는 아무 카드를 내고,
            // 방어 카드뿐이면 한 장 내서 손패가 통째로 바뀐 뒤 다시 찾는다. 이긴 마지막 행동을 돌려준다.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var hand = run.Battle.Hand;
                int index = HandIndex(hand, card => card.Definition.Id == baseCardId);
                if (index < 0)
                    index = HandIndex(hand, card => card.Definition.Dice.Any(die => die.Kind == CardDieKind.Attack));
                var result = run.PlayCard(Math.Max(index, 0));
                if (result.Status == BattleStatus.Won)
                    return result;
                Assert.That(result.Status, Is.EqualTo(BattleStatus.Ongoing), "the hand is only a weak card or guards: keep going, do not lose");
            }

            Assert.Fail("no attack card showed up in eight hands");
            return null;
        }

        private static SixSidedDie[] StrongDice() => Enumerable.Range(0, 4)
            .Select(index => new SixSidedDie(Enumerable.Range(200 + index * 10, SixSidedDie.FaceCount))).ToArray();
    }
}
