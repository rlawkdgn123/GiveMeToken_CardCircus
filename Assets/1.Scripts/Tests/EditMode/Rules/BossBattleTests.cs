using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class BossBattleTests
    {
        [Test]
        public void DefaultDataAddsPhasesOnlyToBossesTwoAndThree()
        {
            var balance = CombatDataLoader.LoadDefault();
            Assert.That(balance.BossRewards.RerollStacks, Is.EqualTo(20));
            Assert.That(balance.BossRewards.InnovationChoices, Is.EqualTo(3));
            Assert.That(balance.Enemies.All.Where(enemy => enemy.Tier != EnemyTier.Boss)
                .All(enemy => enemy.BossPhase == null), Is.True);
            Assert.That(balance.Enemies.Get(1, EnemyTier.Boss).BossPhase, Is.Null);

            var second = balance.Enemies.Get(2, EnemyTier.Boss);
            Assert.That(second.Manpower, Is.EqualTo(72));
            Assert.That(second.AttackFaces, Is.EqualTo(new[] { 3, 4, 5, 5, 6, 6 }));
            Assert.That(second.CardsPerAction, Is.EqualTo(2));
            Assert.That(second.AttackDiceCount, Is.EqualTo(2));
            Assert.That(second.BossPhase.HealthThresholdPercent, Is.EqualTo(50));
            Assert.That(second.BossPhase.CardsPerAction, Is.EqualTo(2));
            Assert.That(second.BossPhase.AttackDiceCount, Is.EqualTo(3));

            var third = balance.Enemies.Get(3, EnemyTier.Boss);
            Assert.That(third.Manpower, Is.EqualTo(120));
            Assert.That(third.AttackFaces, Is.EqualTo(new[] { 5, 6, 6, 7, 7, 8 }));
            Assert.That(third.CardsPerAction, Is.EqualTo(2));
            Assert.That(third.AttackDiceCount, Is.EqualTo(2));
            Assert.That(third.BossPhase.HealthThresholdPercent, Is.EqualTo(50));
            Assert.That(third.BossPhase.CardsPerAction, Is.EqualTo(1));
            Assert.That(third.BossPhase.AttackDiceCount, Is.EqualTo(2));
        }

        [Test]
        public void BossTwoIncreasesAttackDiceWithoutLengtheningTheCountAlreadyInProgress()
        {
            var balance = CombatDataLoader.LoadDefault();
            var enemy = balance.Enemies.Get(2, EnemyTier.Boss);
            var random = new ScriptedRandom(Enumerable.Repeat(0, 5).ToArray());
            var battle = BattleState.Start(balance, enemy, FlatDice(18, 0, 0, 0), random, 10);

            var beforeThreshold = battle.PlayCard(0);
            Assert.That(beforeThreshold.PhaseTransition, Is.Null);
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(battle.CurrentAttackDiceCount, Is.EqualTo(2));

            var throughThreshold = battle.PlayCard(0);
            var phase = throughThreshold.PhaseTransition;
            Assert.That(phase, Is.Not.Null);
            Assert.That(phase.PreviousRemainingCount, Is.EqualTo(1));
            Assert.That(phase.CurrentRemainingCount, Is.EqualTo(1));
            Assert.That(phase.PreviousAttackDiceCount, Is.EqualTo(2));
            Assert.That(phase.CurrentAttackDiceCount, Is.EqualTo(3));
            Assert.That(throughThreshold.EnemyAttacked, Is.True);
            Assert.That(throughThreshold.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3, 3, 3 }));
            Assert.That(throughThreshold.EnemyDamage, Is.EqualTo(new BigInteger(9)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(2));
            Assert.That(battle.IsBossPhaseActive, Is.True);
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(9)));
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void BossThreeAtExactHalfClampsBeforeCurrentCardAndTransitionsOnlyOnce()
        {
            var balance = CombatDataLoader.LoadDefault();
            var enemy = balance.Enemies.Get(3, EnemyTier.Boss);
            var dice = FlatDice(0, 0, 0, 0);
            dice[0] = new SixSidedDie(new[] { 20, 30, 60, 61, 62, 63 });
            var random = new ScriptedRandom(2, 0, 0, 0, 0, 0);
            var battle = BattleState.Start(balance, enemy, dice, random, 10);

            var first = battle.PlayCard(0);
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(60)));
            Assert.That(first.PhaseTransition.PreviousRemainingCount, Is.EqualTo(2));
            Assert.That(first.PhaseTransition.CurrentRemainingCount, Is.EqualTo(1));
            Assert.That(first.EnemyDamage, Is.EqualTo(new BigInteger(10)));
            Assert.That(battle.CurrentCardsPerAction, Is.EqualTo(1));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));

            var second = battle.PlayCard(0);
            Assert.That(second.PhaseTransition, Is.Null);
            Assert.That(second.EnemyAttacked, Is.True);
            Assert.That(second.EnemyDamage, Is.EqualTo(new BigInteger(10)));
            Assert.That(battle.CardsSubmitted, Is.EqualTo(2));
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(20)));
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void DefeatingHitDoesNotTriggerPhaseOrSpendAnEnemyRoll()
        {
            var balance = CombatDataLoader.LoadDefault();
            var enemy = balance.Enemies.Get(2, EnemyTier.Boss);
            var random = new ScriptedRandom(0);
            var battle = BattleState.Start(balance, enemy, FlatDice(73, 0, 0, 0), random, 10);
            var result = battle.PlayCard(0);

            Assert.That(result.PhaseTransition, Is.Null);
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.DidOverkill, Is.True);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(77)));
            Assert.That(battle.VictoryReward, Is.EqualTo(result.VictoryReward));
            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(battle.CardsSubmitted, Is.EqualTo(1));
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void MinimumPerkRerollsImmediatelyThenCardUsesTheFinalFaceOnceAndSkipsUnusedDice()
        {
            var balance = CombatDataLoader.LoadDefault();
            var enemy = balance.Enemies.Get(3, EnemyTier.Easy);
            var dice = Enumerable.Range(1, 4)
                .Select(min => new SixSidedDie(new[] { min, min, min + 1, min + 2, min + 3, min + 4 })).ToArray();
            var card = new CardDefinition("reroll-test", 3, new[]
            {
                new CardStep(1, new[] { new CardDiceRule(1, "odd", 0, CardDiceTarget.Die(2), "mul", 2) }),
                new CardStep(2, hit: CardHit.Full)
            });
            // 카드는 1·2번만 굴린다. 3·4번은 최솟값이 나올 주사위라도 굴리지 않으므로 난수와 재굴림을 쓰지 않는다.
            var random = new ScriptedRandom(1, 0, 0, 5);
            var battle = BattleState.Start(balance, enemy, dice, random, 10,
                deck: Enumerable.Repeat(card, 4), startingRerollStacks: 2);

            var result = battle.PlayCard(0);

            Assert.That(result.PlayerRolls, Is.EqualTo(new BigInteger[] { 1, 6 }));
            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(new BigInteger[] { 1, 12 }));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(12)));
            Assert.That(result.Rerolls.Select(roll => roll.DieNumber), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(result.Rerolls.Select(roll => roll.InitialFace), Is.EqualTo(new BigInteger[] { 1, 2 }));
            Assert.That(result.Rerolls.Select(roll => roll.FinalFace), Is.EqualTo(new BigInteger[] { 1, 6 }));
            Assert.That(result.Rerolls.Select(roll => roll.StacksBefore), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(result.Rerolls.Select(roll => roll.StacksAfter), Is.EqualTo(new[] { 1, 0 }));
            Assert.That(battle.RemainingRerollStacks, Is.Zero);
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void CountersTrackActualDamageAndOverkillAndPassDoesNotSubmitACard()
        {
            var balance = CombatDataLoader.LoadDefault();
            var enemy = new EnemyDefinition("counter-test", 1, EnemyTier.Easy, 10, 1, 1, Enumerable.Repeat(3, 6));
            var random = new ScriptedRandom(Enumerable.Repeat(0, 4).ToArray());
            var battle = BattleState.Start(balance, enemy, FlatDice(6, 0, 0, 0), random, 10);

            battle.Pass();
            Assert.That(battle.CardsSubmitted, Is.Zero);
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(3)));
            battle.PlayCard(0);
            var winning = battle.PlayCard(0);

            Assert.That(battle.CardsSubmitted, Is.EqualTo(2));
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(6)));
            Assert.That(battle.DidOverkill, Is.True);
            Assert.That(battle.VictoryReward, Is.EqualTo(new BigInteger(15)));
            Assert.That(winning.VictoryReward, Is.EqualTo(battle.VictoryReward));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(33)));
            Assert.That(random.Remaining, Is.Zero);
        }

        private static SixSidedDie[] FlatDice(params int[] faces) =>
            faces.Select(face => new SixSidedDie(Enumerable.Repeat(face, SixSidedDie.FaceCount))).ToArray();

        private sealed class ScriptedRandom : Random
        {
            private readonly Queue<int> values;
            public int Remaining => values.Count;

            public ScriptedRandom(params int[] values) => this.values = new Queue<int>(values);

            public override int Next(int maxValue)
            {
                Assert.That(values.Count, Is.Positive, "Unexpected extra dice or shuffle draw.");
                int value = values.Dequeue();
                Assert.That(value, Is.GreaterThanOrEqualTo(0).And.LessThan(maxValue));
                return value;
            }
        }
    }
}
