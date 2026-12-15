using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    public sealed class CombatBenchmarkTests
    {
        [Test]
        public void UsesActualBattleDamageCostsAndRewardsForBenchmarkTotals()
        {
            var balance = CombatDataLoader.LoadDefault();
            var snapshot = Snapshot(balance, FlatDice(4, 0, 0, 0));
            var result = new CombatBenchmark().Measure(balance, Enemy(10, attackFace: 2),
                20, new[] { snapshot }, trials: 2, seed: 19);

            Assert.That(result.Wins, Is.EqualTo(2));
            Assert.That(result.WinWithinTwoCards, Is.Zero);
            Assert.That(result.TotalCardsSubmitted, Is.EqualTo(6));
            Assert.That(result.TotalCardsResolved, Is.EqualTo(6));
            Assert.That(result.TotalCardDamage, Is.EqualTo(new BigInteger(24)));
            Assert.That(result.TotalCardCost, Is.EqualTo(new BigInteger(18)));
            Assert.That(result.TotalIncomingDamage, Is.EqualTo(new BigInteger(16)));
            Assert.That(result.TotalRewards, Is.EqualTo(new BigInteger(60)));
            Assert.That(result.MeanCardDamage, Is.EqualTo(4));
            Assert.That(result.MeanNetHealthDelta, Is.EqualTo(13));
            Assert.That(result.MeanWinningNetHealthDelta, Is.EqualTo(13));
            Assert.That(result.IncomingDamageP50, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.IncomingDamageP90, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.IncomingDamageP99, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.MaxIncomingDamage, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.IncomingDamageBands, Is.EqualTo(new[] { 0, 2, 0, 0, 0 }));
        }

        [Test]
        public void ExpectedDamagePolicyAccountsForConditionalModifiersAndAvoidsFatalPaymentWhenPossible()
        {
            var balance = CombatDataLoader.LoadDefault();
            var conditional = new CardDefinition("conditional", 3, new[]
            {
                new CardStep(1, new[] { new CardDiceRule(1, "odd", 0, CardDiceTarget.Die(2), "mul", 2) }),
                new CardStep(2, hit: CardHit.Full)
            });
            var fatal = new CardDefinition("fatal", 5, new[] { new CardStep(1), new CardStep(2, hit: new CardHit(100, 1)) });
            var snapshot = Snapshot(balance, FlatDice(3, 5, 1, 1), balance.BaseCard, fatal, conditional, balance.BaseCard);

            var result = new CombatBenchmark().Measure(balance, Enemy(11, attackFace: 1),
                10, new[] { snapshot }, trials: 1, seed: 19, startingHealth: 5, maxCardsPerTrial: 1);

            Assert.That(result.TotalCardCost, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.TotalCardDamage, Is.EqualTo(new BigInteger(10)));
            Assert.That(result.TotalIncomingDamage, Is.EqualTo(BigInteger.One));
            Assert.That(result.Capped, Is.EqualTo(1));
            Assert.That(result.Defeats, Is.Zero);
        }

        [Test]
        public void CyclesCohortMembersAndUsesNearestRankForDamageQuantiles()
        {
            var balance = CombatDataLoader.LoadDefault();
            var snapshots = new[]
            {
                Snapshot(balance, FlatDice(10, 1, 1, 1)),
                Snapshot(balance, FlatDice(4, 1, 1, 1))
            };
            var benchmark = new CombatBenchmark();
            var result = benchmark.Measure(balance, Enemy(10, attackFace: 2), 10, snapshots, trials: 4, seed: 19);
            var replay = benchmark.Measure(balance, Enemy(10, attackFace: 2), 10, snapshots, trials: 4, seed: 19);

            Assert.That(result.Wins, Is.EqualTo(4));
            Assert.That(result.WinWithinTwoCards, Is.EqualTo(2));
            Assert.That(result.IncomingDamageP50, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.IncomingDamageP90, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.IncomingDamageP99, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.IncomingDamageBands, Is.EqualTo(new[] { 2, 2, 0, 0, 0 }));
            Assert.That(replay.TotalNetHealthDelta, Is.EqualTo(result.TotalNetHealthDelta));
            Assert.That(replay.IncomingDamageBands, Is.EqualTo(result.IncomingDamageBands));
        }

        [Test]
        public void DistinguishesAStalledDeckFromFatalPaymentAndEnemyDefeat()
        {
            var balance = CombatDataLoader.LoadDefault();
            var benchmark = new CombatBenchmark();
            var zero = Snapshot(balance, FlatDice(0, 0, 0, 0));
            var positive = Snapshot(balance, FlatDice(4, 0, 0, 0));
            var enemy = Enemy(11, attackFace: 35);
            var stalled = benchmark.Measure(balance, enemy, 10, new[] { zero }, trials: 1, seed: 19);
            var payment = benchmark.Measure(balance, enemy, 10, new[] { positive }, trials: 1, seed: 19, startingHealth: 3);
            var defeat = benchmark.Measure(balance, enemy, 10, new[] { positive }, trials: 1, seed: 19);

            Assert.That(stalled.Stalled, Is.EqualTo(1));
            Assert.That(stalled.TotalCardsSubmitted, Is.Zero);
            Assert.That(payment.Defeats, Is.EqualTo(1));
            Assert.That(payment.TotalCardsSubmitted, Is.EqualTo(1));
            Assert.That(payment.TotalCardsResolved, Is.Zero);
            Assert.That(payment.TotalNetHealthDelta, Is.EqualTo(new BigInteger(-3)));
            Assert.That(defeat.Defeats, Is.EqualTo(1));
            Assert.That(defeat.TotalCardsResolved, Is.EqualTo(1));
            Assert.That(defeat.TotalNetHealthDelta, Is.EqualTo(new BigInteger(-38)));
            Assert.That(defeat.IncomingDamageBands, Is.EqualTo(new[] { 0, 0, 0, 0, 1 }));
            Assert.That(defeat.MeanWinningNetHealthDelta, Is.Null);
        }

        private static CombatBuildSnapshot Snapshot(CombatData balance, SixSidedDie[] dice, params CardDefinition[] deck)
        {
            return new CombatBuildSnapshot(CombatBuildArchetype.BasicOnly, 1, 0, dice,
                deck.Length == 0 ? balance.CreateStartingDeck().ToArray() : deck);
        }

        private static SixSidedDie[] FlatDice(params int[] faces) =>
            faces.Select(face => new SixSidedDie(Enumerable.Repeat(face, SixSidedDie.FaceCount))).ToArray();

        private static EnemyDefinition Enemy(int manpower, int attackFace) => new EnemyDefinition(
            "benchmark-enemy", 1, EnemyTier.Easy, manpower, 1, 1, Enumerable.Repeat(attackFace, SixSidedDie.FaceCount));
    }
}
