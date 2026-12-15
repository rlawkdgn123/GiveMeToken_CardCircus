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
            Assert.That(run.GetCardGrade(combat.BaseCard.Id), Is.EqualTo(CardGrade.Basic));
            Assert.That(run.GetCardGrade("unlisted"), Is.EqualTo(CardGrade.Basic));
            Assert.That(run.CardGradeRank(new CardDefinition(strong.Id, strong.Cost)), Is.Zero);
            Assert.That(run.CardGradeRank(normal), Is.EqualTo(1));
            Assert.That(run.CardGradeRank(combat.BaseCard), Is.EqualTo(2));
            Assert.That(run.CardGradeRank(new CardDefinition("unlisted", 1)), Is.EqualTo(2));
            Assert.That(run.MinimumDeckSize, Is.EqualTo(shop.CardRemoval.MinimumDeckSize));
        }

        [Test]
        public void ThreeChaptersCarryResourcesAndOpenSixShopsEachBeforeClearing()
        {
            var combat = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            var run = new RunProgression(combat, shop, StrongDice(), seed: 41);
            var generalOrder = new[] { EnemyTier.Easy, EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Medium, EnemyTier.Hard };

            for (int chapter = 1; chapter <= 3; chapter++)
            {
                Assert.That(run.AvailableChapter, Is.EqualTo(chapter));
                Assert.Throws<InvalidOperationException>(() => run.SelectChapter(chapter + 1));
                BigInteger startingHealth = run.Health;
                var startingDeck = run.Deck.ToArray();
                var startingDice = run.Dice.ToArray();
                int startingStacks = run.RerollStacks;
                run.SelectChapter(chapter);

                Assert.That(run.Chapter, Is.EqualTo(chapter));
                Assert.That(run.Health, Is.EqualTo(startingHealth));
                Assert.That(run.Deck, Is.EqualTo(startingDeck));
                Assert.That(run.Dice, Is.EqualTo(startingDice));
                Assert.That(run.RerollStacks, Is.EqualTo(startingStacks));
                Assert.That(run.NodePreview.Count(kind => kind == NodeKind.GeneralBattle), Is.EqualTo(5));
                Assert.That(run.NodePreview.Count(kind => kind == NodeKind.Event), Is.EqualTo(3));
                run.ConfirmNodePreview();
                Assert.That(run.AvailableNodes.Count(node => node.IsFaceUp), Is.EqualTo(3));

                int shopsBefore = run.ShopVisits;
                for (int visited = 0; visited < 9; visited++)
                {
                    Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
                    var kind = run.SelectNode(run.AvailableNodes[0].Id);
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
                    Assert.That(run.PendingEnemy.Chapter, Is.EqualTo(chapter));
                    WinBattle(run, combat.BaseCard.Id);
                    BigInteger victoryHealth = run.Health;
                    run.CompleteBattle();

                    if (kind == NodeKind.GeneralBattle && completedGenerals == 2)
                    {
                        Assert.That(run.Phase, Is.EqualTo(RunPhase.ElitePreview));
                        Assert.That(run.NodePreview, Is.EqualTo(new[] { NodeKind.Elite }));
                        run.ConfirmNodePreview();
                    }

                    Assert.That(run.Phase, Is.EqualTo(RunPhase.Shop));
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
                Assert.That(run.PendingEnemy.Tier, Is.EqualTo(EnemyTier.Boss));
                var winningHit = WinBattle(run, combat.BaseCard.Id);
                BigInteger bossEndHealth = run.Health;
                int bossEndStacks = run.RerollStacks;
                run.CompleteBattle();

                Assert.That(run.Phase, Is.EqualTo(RunPhase.BossReward));
                Assert.That(run.ShopVisits, Is.EqualTo(chapter * 6));
                Assert.That(run.ModificationOffers, Is.Empty);
                Assert.That(run.LastBossHealthReward, Is.EqualTo(winningHit.VictoryReward));
                Assert.That(run.Health, Is.EqualTo(bossEndHealth));
                Assert.That(run.BaseCardFaceBonus, Is.EqualTo(new BigInteger(chapter * 2)));
                Assert.That(run.RerollStacks, Is.EqualTo(bossEndStacks + 20));
                Assert.That(run.InnovationChoices, Is.Empty);
                run.ContinueBossReward();
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Cleared));
            Assert.That(run.AvailableChapter, Is.Null);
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
            var battleNode = run.AvailableNodes.First(node => node.Kind == NodeKind.GeneralBattle);
            run.SelectNode(battleNode.Id);
            WinBattle(run, combat.BaseCard.Id);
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
                var card = run.AvailableNodes.FirstOrDefault(node => node.Kind == NodeKind.Event);
                if (card.Kind != NodeKind.Event)
                    card = run.AvailableNodes[0];
                if (run.SelectNode(card.Id) == NodeKind.Event)
                    break;

                WinBattle(run, combat.BaseCard.Id);
                run.CompleteBattle();
                if (run.Phase == RunPhase.ElitePreview)
                    run.ConfirmNodePreview();
                run.LeaveShop();
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Event));
            BigInteger eventStartHealth = run.Health;
            int shopVisits = run.ShopVisits;
            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Battle.Enemy, Is.SameAs(combat.Enemies.Get(1, EnemyTier.Medium)));
            Assert.That(run.Battle.LeverageTenths, Is.EqualTo(10));
            Assert.That(run.PlayCard(0).Status, Is.EqualTo(BattleStatus.Won));
            run.CompleteBattle();

            Assert.That(run.LastEventGoalMet, Is.EqualTo(meetGoal));
            Assert.That(run.Health, Is.EqualTo(eventStartHealth + (meetGoal ? 10 : 0)));
            Assert.That(run.ShopVisits, Is.EqualTo(shopVisits));
            Assert.That(run.ModificationOffers, Is.Empty);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.NodeSelect));
        }

        private static BattleActionResult WinBattle(RunProgression run, string baseCardId)
        {
            BigInteger health = run.Health;
            run.StartBattle(10);
            Assert.That(run.Battle.PlayerHealth, Is.EqualTo(health));
            int baseCardIndex = Enumerable.Range(0, run.Battle.Hand.Count)
                .First(index => run.Battle.Hand[index].Definition.Id == baseCardId);
            var result = run.PlayCard(baseCardIndex);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            return result;
        }

        private static SixSidedDie[] StrongDice() => Enumerable.Range(0, 4)
            .Select(index => new SixSidedDie(Enumerable.Range(200 + index * 10, SixSidedDie.FaceCount))).ToArray();
    }
}
