using System;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Progression;
using Game.App.Runs;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class DiceTrialTests
    {
        private CombatData combat;
        private CardDefinition[] cards;
        [SetUp]
        public void Load()
        {
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            var legacy = CombatDataLoader.LoadDefault();
            combat = DiceTrial.Load(legacy, ref shop);
            cards = shop.Cards.Products.Select(p => p.Card).ToArray();
            Assert.That(cards.Select(c => c.DraftNumber), Is.EquivalentTo(Enumerable.Range(1,290)));
            Assert.That(cards.Select(c => c.Name).Distinct().Count(), Is.EqualTo(290));
            Assert.That(shop.Cards.SlotCount, Is.EqualTo(4));
            Assert.That(cards.Any(c => legacy.FindCard(c.Id) != null), Is.False);
            Assert.That(combat.Cards.Count, Is.EqualTo(292));
            Assert.That(legacy.Cards.All(c => combat.FindCard(c.Id) == null && combat.FindEnemyCard(c.Id) == c), Is.True);
            Assert.That(combat.CreateStartingDeck().All(c => c.Cost == 1 && !c.Removable), Is.True);
            Assert.That(combat.CreateStartingDeck().Count(), Is.EqualTo(6));
        }

        private BattleState Start(params string[] names)
        {
            var deck = names.Select(n => cards.Single(c => c.Name == n)).Concat(combat.CreateStartingDeck());
            return BattleState.Start(combat, BattleKit.DiceEnemy(1000, 8), BattleKit.FlatDice(2),
                new Random(4), 10, deck:deck, shuffleDeck:false);
        }

        [Test]
        public void TrialHasSixShopsPerChapterIncludingTheEliteVictory()
        {
            var source = SimulationDataLoader.LoadDefault();
            var shop = source.Settings.Shop;
            var data = DiceTrial.Load(CombatDataLoader.LoadDefault(), ref shop);
            Assert.That(shop.VisitCount, Is.EqualTo(18));
            var run = new RunProgression(data, shop, source.StartingDice("basic"), 41);
            for (int chapter=1; chapter<=3; chapter++)
            {
                run.SelectChapter(chapter);
                run.ConfirmNodePreview();
                while (!run.IsBossNext)
                {
                    while (run.CanFlipNode) run.FlipNode(run.AvailableNodes.First(n=>!n.IsFaceUp).Id);
                    if (run.SelectNode(run.AvailableNodes.First(n=>n.IsFaceUp).Id)==NodeKind.Event)
                    {
                        run.CompleteUnconfiguredEvent();
                        continue;
                    }
                    run.StartBattle(10);
                    run.DebugWinBattle();
                    run.CompleteBattle();
                    if (run.IsElitePreviewPending) run.ConfirmNodePreview();
                    Assert.That(run.Phase, Is.EqualTo(RunPhase.Shop));
                    run.LeaveShop();
                }
                Assert.That(run.ShopVisits, Is.EqualTo(chapter*6));
                run.StartBattle(10);
                run.DebugWinBattle();
                run.CompleteBattle();
                if (run.Phase==RunPhase.BossReward) run.ContinueBossReward();
            }
        }

        [Test]
        public void EveryOfferCanBePlayedAndAccountsForEveryCopy()
        {
            foreach (var c in cards)
            {
                var b = Start(c.Name);
                var hp = b.PlayerHealth;
                var result = b.PlayCard(0);
                Assert.That(result.PaidCost, Is.EqualTo(c.Cost), c.Name);
                int heal = c.DraftNumber == 189 ? 2 : 0; // 고정 눈 2에서 190의 회복 조건 미달
                Assert.That(b.PlayerHealth, Is.EqualTo(hp-c.Cost+heal), c.Name);
                Assert.That(b.Hand.Count, Is.EqualTo(4));
                Assert.That(b.DrawCount+b.Hand.Count+b.DiscardPile.Count+b.Exhausted.Count, Is.EqualTo(7), c.Name);
                Assert.That(result.PileMoves.Last().Kind, Is.EqualTo(c.Cycle.Exhaust ? PileMoveKind.PlayedExhausted :
                    c.Cycle.ReturnToDraw ? PileMoveKind.PlayedReturned : PileMoveKind.PlayedDiscarded));
            }
        }

        private BattleState Play(int id)
        {
            var b = Start(cards.Single(c => c.DraftNumber == id).Name);
            b.PlayCard(0);
            return b;
        }

        [Test]
        public void IdenticalFacesPreserveOneCopyWithAllThreeStacks()
        {
            var b = Play(254);
            Assert.That(b.Hand.Select(card => card.Preservation), Is.EquivalentTo(new[]{3,0,0,0}));
        }

        [Test]
        public void TimingAndCapsUseTheResolvedRoll()
        {
            Assert.That(Play(65).Self.Luck, Is.EqualTo(2));
            Assert.That(Play(70).Self.Unluck, Is.EqualTo(3));
            Assert.That(Play(81).Self.Unluck, Is.EqualTo(4));
            Assert.That(Play(91).Foe.Bleed, Is.EqualTo(3));
            Assert.That(Play(98).Foe.Wound, Is.EqualTo(2));
            var b = Play(109);
            Assert.That(b.Foe.Bleed, Is.Zero);
            Assert.That(b.Foe.Wound, Is.EqualTo(1));
            Assert.That(Play(116).Self.Counter, Is.EqualTo(4));
            Assert.That(Play(121).Self.Barrier, Is.EqualTo(8));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void PaymentIsRejectedAboveBalanceAndLethalAtEquality(int chips)
        {
            var first = cards.Single(c => c.DraftNumber == 189);
            var deck = new[] { first }.Concat(combat.CreateStartingDeck());
            var b = BattleState.Start(combat, BattleKit.DiceEnemy(1000, 8), BattleKit.FlatDice(2),
                new Random(4), 10, startingHealth:chips, deck:deck, shuffleDeck:false);
            b.Self.Excess = 1;
            Assert.That(b.PreviewCard(0).CanAfford, Is.EqualTo(chips == 2));
            if (chips == 1)
            {
                Assert.Throws<InvalidOperationException>(() => b.PlayCard(0));
                Assert.That(b.CardsSubmitted, Is.Zero);
                Assert.That(b.Status, Is.EqualTo(BattleStatus.Ongoing));
            }
            else
            {
                b.PlayCard(0);
                Assert.That(b.Status, Is.EqualTo(BattleStatus.Dead));
            }
            Assert.That(b.Hand[0].Definition, Is.SameAs(first));
            Assert.That(b.Exhausted.Count, Is.Zero);
        }

        [Test]
        public void SavingIsConsumedOnceEvenIfItExceedsThePrice()
        {
            var b = Start("묵힌 일격");
            b.Self.Saving = 4;
            b.Self.Excess = 2;
            Assert.That(b.PreviewCard(0).Cost, Is.Zero);
            Assert.That(b.PlayCard(0).PaidCost, Is.Zero);
            Assert.That(b.Self.Saving, Is.Zero);
            Assert.That(b.PreviewCard(0).Cost, Is.EqualTo(3));
        }

        [Test]
        public void RetentionAndEchoApplyBeforeResolution()
        {
            var b = Start("기세 모으기", "묵힌 일격", "박수갈채", "준비 운동");
            var retained = b.Hand[1];
            var first = b.PlayCard(0);
            Assert.That(first.EchoInstanceIds, Is.EqualTo(new[]{2,3}));
            Assert.That(first.AppliedWarmup, Is.EqualTo(1));
            Assert.That(b.Momentum, Is.EqualTo(5));
            Assert.That(b.Hand[0], Is.SameAs(retained));
            Assert.That(retained.Preservation, Is.EqualTo(1));
            var before = b.EnemyManpower;
            var second = b.PlayCard(0);
            Assert.That(second.Submission.Retentions, Is.EqualTo(1));
            Assert.That(before-b.EnemyManpower, Is.EqualTo(new System.Numerics.BigInteger(7)));
        }
    }
}
