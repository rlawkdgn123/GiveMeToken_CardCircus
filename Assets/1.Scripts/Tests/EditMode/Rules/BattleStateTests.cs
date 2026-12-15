using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class BattleStateTests
    {
        [Test]
        public void BaseCardPaysThenRollsOnlyDieOneThenAppliesBoostedHitAndCountsOnce()
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom(3);
            var dice = new[]
            {
                new SixSidedDie(Enumerable.Range(10, SixSidedDie.FaceCount)),
                new SixSidedDie(Enumerable.Range(20, SixSidedDie.FaceCount)),
                new SixSidedDie(Enumerable.Range(30, SixSidedDie.FaceCount)),
                new SixSidedDie(Enumerable.Range(40, SixSidedDie.FaceCount))
            };
            var battle = BattleState.Start(balance, Enemy(100, 3), dice, random, 50, baseCardFaceBonus: 2);
            random.OnNext = () =>
            {
                Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(27)));
                Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(100)));
                Assert.That(battle.RemainingEnemyCount, Is.EqualTo(3));
            };

            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(battle.Hand.All(card => ReferenceEquals(card.Definition, balance.BaseCard)), Is.True);
            var result = battle.PlayCard(1);

            Assert.That(result.PlayerRolls, Is.EqualTo(new BigInteger[] { 13 }));
            Assert.That(result.CardDiceCount, Is.EqualTo(1));
            Assert.That(result.CardHits.Select(hit => (hit.DieNumber, hit.Face, hit.Damage)),
                Is.EqualTo(new[] { (1, new BigInteger(13), new BigInteger(15)) }));
            Assert.That(result.CardStoppedEarly, Is.False);
            Assert.That(result.PaidCost, Is.EqualTo(3));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(15)));
            Assert.That(result.EnemyAttackRolls, Is.Empty);
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(85)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(2));
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 0, 2, 3, 1 }));
            Assert.That(battle.DiscardPile, Is.Empty);
            Assert.That(random.CallCount, Is.EqualTo(1));
        }

        [Test]
        public void EmptyDrawPileShufflesDiscardAndDrawsImmediately()
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom(Enumerable.Repeat(0, 13).ToArray());
            var deck = Enumerable.Repeat(balance.BaseCard, 5);
            var battle = BattleState.Start(balance, Enemy(100, 10), FlatDice(1), random, 10, deck: deck);

            Assert.That(battle.DrawCount, Is.EqualTo(1));
            Assert.That(random.CallCount, Is.Zero);
            battle.PlayCard(0);
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(battle.DiscardPile.Select(card => card.InstanceId), Is.EqualTo(new[] { 0 }));
            Assert.That(battle.DrawCount, Is.Zero);

            battle.PlayCard(0);
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 2, 3, 4, 1 }));
            Assert.That(battle.DrawCount, Is.EqualTo(1));
            Assert.That(battle.DiscardPile, Is.Empty);
            Assert.That(random.Bounds, Is.EqualTo(new[] { 6, 6, 2 }));

            battle.PlayCard(0);
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 3, 4, 1, 0 }));
            Assert.That(battle.DiscardPile.Select(card => card.InstanceId), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void DrawPileCardsListsTheRemainingDrawPileInActualDrawOrderAsASnapshot()
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom(Enumerable.Repeat(0, 10).ToArray());
            var battle = BattleState.Start(balance, Enemy(100, 10), FlatDice(1), random, 10,
                deck: Enumerable.Repeat(balance.BaseCard, 7));

            var opening = battle.DrawPileCards;
            Assert.That(opening.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 5, 6 }));
            Assert.That(battle.DrawCount, Is.EqualTo(3));

            battle.PlayCard(0);
            Assert.That(battle.Hand.Last().InstanceId, Is.EqualTo(opening[0].InstanceId), "index 0 is the next card drawn");
            Assert.That(battle.DrawPileCards.Select(card => card.InstanceId), Is.EqualTo(new[] { 5, 6 }));
            Assert.That(opening.Select(card => card.InstanceId), Is.EqualTo(new[] { 4, 5, 6 }), "earlier result is a snapshot");

            var all = battle.DrawPileCards.Concat(battle.Hand).Concat(battle.DiscardPile).Select(card => card.InstanceId);
            Assert.That(all.OrderBy(id => id), Is.EqualTo(Enumerable.Range(0, 7)));
        }

        [TestCase(3, 0)]
        [TestCase(2, -1)]
        public void FatalPaymentIsPreviewedAndEndsBattleBeforeAnyOtherProcessing(int startingHealth, int remainingHealth)
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom();
            var battle = BattleState.Start(balance, Enemy(100, 1), FlatDice(20), random, 10,
                startingHealth: startingHealth);
            var hand = battle.Hand.ToArray();
            var preview = battle.PreviewCard(0);

            Assert.That(preview.WouldBeFatal, Is.True);
            Assert.That(preview.Cost, Is.EqualTo(3));
            Assert.That(preview.HealthAfterPayment, Is.EqualTo(new BigInteger(remainingHealth)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(startingHealth)));

            var result = battle.PlayCard(0);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(result.PaidCost, Is.EqualTo(3));
            Assert.That(result.PlayerRolls, Is.Empty);
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.EnemyAttackRolls, Is.Empty);
            Assert.That(result.VictoryReward, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(remainingHealth)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(100)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(battle.Hand, Is.EqualTo(hand));
            Assert.That(battle.DiscardPile, Is.Empty);
            Assert.That(random.CallCount, Is.Zero);
            Assert.Throws<InvalidOperationException>(() => battle.Pass());
        }

        [Test]
        public void AtUnitLeverageEnemyDamageEqualsSumOfRecordedRollsForCardAndPass()
        {
            var random = new ScriptedRandom(0, 5, 0, 2, 3, 4, 2);
            var battle = BattleState.Start(CombatDataLoader.LoadDefault(), Enemy(100, 1, 3), FlatDice(1), random, 10);
            var card = battle.PlayCard(0);
            var pass = battle.Pass();

            Assert.That(card.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3, 1, 2 }));
            Assert.That(pass.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 2, 3, 2 }));
            foreach (var result in new[] { card, pass })
            {
                var total = result.EnemyAttackRolls.Aggregate(BigInteger.Zero, (sum, face) => sum + face);
                Assert.That(result.EnemyDamage, Is.EqualTo(total));
            }
            Assert.That(battle.IncomingDamage, Is.EqualTo(card.EnemyDamage + pass.EnemyDamage));
            Assert.That(random.Bounds, Is.EqualTo(Enumerable.Repeat(6, 7)));
        }

        [Test]
        public void PassKeepsActualEnemyFacesInOrderBeforeApplyingLeverageToTheirSum()
        {
            var random = new ScriptedRandom(5, 0, 2, 1, 1, 1);
            var battle = BattleState.Start(CombatDataLoader.LoadDefault(), Enemy(100, 3, 3), FlatDice(1), random, 11);
            var first = battle.Pass();
            var second = battle.Pass();

            Assert.That(first.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3, 1, 2 }));
            Assert.That(first.EnemyDamage, Is.EqualTo(new BigInteger(7)));
            Assert.That(second.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 1, 1, 1 }));
            Assert.That(second.EnemyDamage, Is.EqualTo(new BigInteger(4)));
            Assert.That(random.CallCount, Is.EqualTo(6));
        }

        [Test]
        public void PassImmediatelyAttacksAndResetsCountWithNoOtherChanges()
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom(0, 5, 5);
            var battle = BattleState.Start(balance, Enemy(100, 3, 2), FlatDice(1), random, 11,
                deck: Enumerable.Repeat(balance.BaseCard, 6));
            battle.PlayCard(0);
            var hand = battle.Hand.ToArray();
            var discarded = battle.DiscardPile.ToArray();

            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(2));
            var result = battle.Pass();
            Assert.That(result.Card, Is.Null);
            Assert.That(result.PaidCost, Is.Zero);
            Assert.That(result.PlayerRolls, Is.Empty);
            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(7)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(20)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(3));
            Assert.That(battle.Hand, Is.EqualTo(hand));
            Assert.That(battle.DiscardPile, Is.EqualTo(discarded));
            Assert.That(battle.DrawCount, Is.EqualTo(1));
            Assert.That(random.CallCount, Is.EqualTo(3));
        }

        [Test]
        public void CountZeroAfterNonlethalCardMakesEnemyAttackAndCanEndBattle()
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom(0, 5);
            var battle = BattleState.Start(balance, Enemy(100, 1), FlatDice(1), random, 15, startingHealth: 7);
            var result = battle.PlayCard(0);

            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3 }));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(-1)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
        }

        [Test]
        public void KillingCardDiscardsAndDrawsBeforeVictoryAndPreventsEnemyAction()
        {
            var balance = CombatDataLoader.LoadDefault();
            var random = new ScriptedRandom(0);
            var battle = BattleState.Start(balance, Enemy(6, 1), FlatDice(7), random, 11,
                deck: Enumerable.Repeat(balance.BaseCard, 5));

            var result = battle.PlayCard(0);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.EnemyAttackRolls, Is.Empty);
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(13)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(40)));
            Assert.That(battle.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(battle.DiscardPile.Select(card => card.InstanceId), Is.EqualTo(new[] { 0 }));
            Assert.That(battle.RemainingEnemyCount, Is.Zero);
            Assert.That(random.CallCount, Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => battle.PlayCard(0));
        }

        [Test]
        public void UnsupportedCardCannotSpendHealthOrRoll()
        {
            var balance = CombatDataLoader.LoadDefault();
            var unsupported = new CardDefinition("future-shop-card", 2);
            var battle = BattleState.Start(balance, Enemy(100, 3), FlatDice(1), new ScriptedRandom(), 10,
                deck: new[] { unsupported, balance.BaseCard, balance.BaseCard, balance.BaseCard });

            Assert.That(battle.PreviewCard(0).HasSupportedEffect, Is.False);
            Assert.Throws<NotSupportedException>(() => battle.PlayCard(0));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(balance.Rules.StartingHealth)));
            Assert.That(battle.Hand.Count, Is.EqualTo(4));
        }

        private static SixSidedDie[] FlatDice(int value)
        {
            var die = new SixSidedDie(Enumerable.Repeat(value, SixSidedDie.FaceCount));
            return Enumerable.Repeat(die, 4).ToArray();
        }

        private static EnemyDefinition Enemy(int manpower, int count, int attackDice = 1)
        {
            return new EnemyDefinition("enemy-test", 1, EnemyTier.Easy, manpower, count, attackDice,
                new[] { 1, 1, 2, 2, 3, 3 });
        }

        private sealed class ScriptedRandom : Random
        {
            private readonly Queue<int> values;
            public List<int> Bounds { get; } = new List<int>();
            public int CallCount => Bounds.Count;
            public Action OnNext { get; set; }

            public ScriptedRandom(params int[] values)
            {
                this.values = new Queue<int>(values);
            }

            public override int Next(int maxValue)
            {
                OnNext?.Invoke();
                Bounds.Add(maxValue);
                Assert.That(values.Count, Is.Positive, "Unexpected random draw.");
                int value = values.Dequeue();
                Assert.That(value, Is.GreaterThanOrEqualTo(0).And.LessThan(maxValue));
                return value;
            }
        }
    }
}
