using System;
using System.Linq;
using Game.Core.Combat;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class DraftBattleTests
    {
        private CombatData data;
        private CardDefinition[] cards;

        [OneTimeSetUp]
        public void Setup()
        {
            var shop = SimulationDataLoader.LoadDefault().Settings.Shop;
            data = DiceTrial.Load(CombatDataLoader.LoadDefault(), ref shop);
            cards = shop.Cards.Products.Select(p => p.Card).ToArray();
        }

        private BattleState Start(params int[] numbers)
        {
            var deck = numbers.Select(n => cards.Single(c => c.DraftNumber == n)).Concat(data.CreateStartingDeck());
            var enemy = BattleKit.DeckEnemy(1000, BattleKit.DeckSpec(4,new[]{"trial-attack","trial-attack"},8,2));
            return BattleState.Start(data,enemy,BattleKit.FlatDice(2),new Random(5),10,
                startingHealth:1000,deck:deck,shuffleDeck:false);
        }

        [Test]
        public void SelectionPreservesRequestedCopyAndRecordsRemaining()
        {
            var b = Start(10,4,3,5);
            var chosen = b.Hand[2];
            b.SetPreservationTargets(chosen.InstanceId);
            b.PlayCard(0);
            Assert.That(b.Hand[1], Is.SameAs(chosen));
            Assert.That(chosen.Preservation, Is.EqualTo(1));
            var play = b.PlayCard(0);
            Assert.That(play.Submission.Remaining, Is.EqualTo(1));
            Assert.That((int)play.Evaluation.DamageDealt, Is.EqualTo(6));
        }

        [TestCase(37,4,8,0,1)]
        [TestCase(37,3,2,3,1)]
        [TestCase(38,16,4,8,2)]
        [TestCase(45,8,16,0,2)]
        [TestCase(49,20,28,0,2)]
        [TestCase(52,6,16,0,2)]
        [TestCase(56,20,6,0,5)]
        [TestCase(62,20,8,0,6)]
        public void MomentumAtCardAndDieBoundaries(int number,int momentum,int damage,int final,int uses)
        {
            var b = Start(number);
            b.Self.Momentum = momentum;
            var play = b.PlayCard(0);
            Assert.That((int)play.Evaluation.DamageDealt, Is.EqualTo(damage));
            Assert.That(play.Evaluation.Uses.Count, Is.EqualTo(uses));
            Assert.That(b.Momentum, Is.EqualTo(final));
        }

        [Test]
        public void CounterSeesBlockedAttackAndBarrierRetainsOnlyRemainder()
        {
            var b = Start(59);
            b.Self.Warmup = 7;
            b.PlayCard(0);
            Assert.That((int)b.PlayerBlock, Is.EqualTo(16));
            b.Self.Barrier = 5;
            b.Self.Counter = 4;
            b.Pass();
            Assert.That((int)b.EnemyManpower, Is.EqualTo(994));
            Assert.That((int)b.PlayerBlock, Is.EqualTo(5));
            Assert.That(b.Self.Barrier + b.Self.Counter, Is.Zero);
        }

        [Test]
        public void SealedRollCannotTriggerCounterOrBleed()
        {
            var b = Start();
            b.Foe.Sealed = 1;
            b.Foe.Bleed = 20;
            b.Self.Counter = 4;
            var result = b.Pass();
            Assert.That(result.EnemyAttackRolls, Is.Empty);
            Assert.That((int)b.EnemyManpower, Is.EqualTo(1000));
            Assert.That(b.Foe.Bleed + b.Foe.Sealed, Is.Zero);
        }

        // 봉인된 주사위 눈을 읽는 적 카드(20008·20106·40003)가 전투를 멈추지 않는다. 굴리지 않은 주사위는 0으로 읽는다.
        [TestCase("20008")]
        [TestCase("20106")]
        [TestCase("40003")]
        public void EnemyCardReadingSealedDieDoesNotStopBattle(string cardId)
        {
            for (int sealedDie = 0; sealedDie < 4; sealedDie++)
            {
                var enemy = BattleKit.DeckEnemy(1000, BattleKit.DeckSpec(4, new[] { cardId, cardId }, 8, 1));
                var b = BattleState.Start(data, enemy, BattleKit.FlatDice(2), new Random(5), 10,
                    startingHealth: 1000, deck: data.CreateStartingDeck(), shuffleDeck: false);
                b.Foe.Sealed = 1 << sealedDie;
                BattleActionResult result = null;
                Assert.DoesNotThrow(() => result = b.Pass(), $"{cardId}, 봉인 {sealedDie + 1}번");
                Assert.That(result.EnemyAttackRolls.Count, Is.LessThan(4));
                Assert.That(b.Foe.Sealed, Is.Zero);
            }
        }

        [Test]
        public void WoundsTickOncePerIntervalAndBleedCannotFinish()
        {
            var b = Start();
            b.Foe.Wound = 2;
            b.Foe.Weak = 3;
            var result = b.Pass();
            Assert.That((int)result.EnemyDamage, Is.EqualTo(2));
            Assert.That((int)b.EnemyManpower, Is.EqualTo(997));
            Assert.That(b.Foe.Wound, Is.EqualTo(1));
            Assert.That(b.Foe.Bleed + b.Foe.Weak, Is.Zero);
            b.Foe.Bleed = 20;
            for (int i = 0; i < 28; i++)
            {
                b.Foe.Bleed = 20;
                b.Pass();
            }
            Assert.That((int)b.EnemyManpower, Is.EqualTo(1));
            b.Self.Counter = 1;
            Assert.That(b.Pass().Status, Is.EqualTo(BattleStatus.Won));
        }

        [Test]
        public void AdditionalCostIsAppliedBeforeSavings()
        {
            var b = Start(33);
            b.Self.Excess = 2;
            b.Self.Saving = 4;
            Assert.That(b.PreviewCard(0).Cost, Is.Zero);
            Assert.That(b.PlayCard(0).PaidCost, Is.Zero);
            Assert.That(b.Self.Saving, Is.Zero);
            Assert.That(b.PreviewCard(0).Cost, Is.EqualTo(3));
            b.Pass();
            Assert.That(b.PreviewCard(0).Cost, Is.EqualTo(1));
        }
    }
}
