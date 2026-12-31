using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    public sealed class CombatBenchmarkTests
    {
        [Test]
        public void UsesActualBattleDamageCostsAndRewardsForBenchmarkTotals()
        {
            var balance = Balance();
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
            var balance = Balance();
            // 1번이 홀수면 2번 ×2를 예약하는 카드: 눈 1, 5 → 피해 1 + 10 = 11, 비용 3.
            var conditional = Normal("conditional",
                A(1, CardEffect.Before(CardCondition.Odd(CardValue.Cur(Self)), CardOp.Mul(CardTarget.Next, 2))), A(2));
            // 비용 5(시작 체력 5로는 낼 수 없다): 기대값이 가장 커도 고르지 않아야 한다.
            var fatal = Normal("fatal", A(1), A(2, CardEffect.Before(null, CardOp.Mul(CardTarget.Self, 100))));
            fatal = new CardDefinition("fatal", CardTier.Normal, 5, 6, true, fatal.Dice);
            var snapshot = Snapshot(balance, FlatDice(1, 5, 1, 1), C10000(), fatal, conditional, C10000());

            var result = new CombatBenchmark().Measure(balance, Enemy(12, attackFace: 1),
                10, new[] { snapshot }, trials: 1, seed: 19, startingHealth: 5, maxCardsPerTrial: 1);

            Assert.That(result.TotalCardCost, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.TotalCardDamage, Is.EqualTo(new BigInteger(11)));
            Assert.That(result.TotalIncomingDamage, Is.EqualTo(BigInteger.One));
            Assert.That(result.Capped, Is.EqualTo(1));
            Assert.That(result.Defeats, Is.Zero);
        }

        // P-004(T122): 벤치마크는 자체 섞기가 없다. 덱은 BattleState가 전투 시작 때 전투 시드로 한 번 섞고, 스냅샷의 덱 순서는 그대로다.
        // 값을 고정하지 않는다(옛 값과 비교하지 않음): 같은 시드(19) 두 번이 같다는 것만 본다.
        [Test]
        public void ASameSeedReplaysTheShuffledBattlesAndTheSnapshotDeckOrderIsUntouched()
        {
            var balance = Balance();
            var deck = new[] { C10000(), C10100(), C10000(), C10100(), C10000(), C10100() };
            var snapshot = Snapshot(balance, new[] { 3, 5, 2, 4 }.Select(face => new SixSidedDie(Enumerable.Repeat(face, SixSidedDie.FaceCount))).ToArray(), deck);
            var before = snapshot.Deck.ToArray();
            var benchmark = new CombatBenchmark();

            var first = benchmark.Measure(balance, Enemy(40, attackFace: 2), 10, new[] { snapshot }, trials: 6, seed: 19);
            var second = benchmark.Measure(balance, Enemy(40, attackFace: 2), 10, new[] { snapshot }, trials: 6, seed: 19);

            Assert.That(snapshot.Deck, Is.EqualTo(before), "the snapshot deck order is the one passed in");
            Assert.That(second.TotalCardsSubmitted, Is.EqualTo(first.TotalCardsSubmitted));
            Assert.That(second.TotalCardDamage, Is.EqualTo(first.TotalCardDamage));
            Assert.That(second.TotalIncomingDamage, Is.EqualTo(first.TotalIncomingDamage));
            Assert.That(second.TotalNetHealthDelta, Is.EqualTo(first.TotalNetHealthDelta));
            Assert.That(second.IncomingDamageBands, Is.EqualTo(first.IncomingDamageBands));
        }

        [Test]
        public void CyclesCohortMembersAndUsesNearestRankForDamageQuantiles()
        {
            var balance = Balance();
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
            var balance = Balance();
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

        // 실제 데이터(CombatBalance.json)와 같은 규칙을 코드로 만든다(Resources 없이 헤드리스로 돈다). 시작 덱은 공격 기본 카드만 4장으로 두어
        // 방어도가 결과에 섞이지 않게 한다(옛 테스트의 기본 카드 4장과 같은 조건).
        private static CombatData Balance()
        {
            var enemies = Enumerable.Range(0, 5).Select(index => new EnemyDefinition($"enemy-{index}", 1,
                (EnemyTier)index, 12, 2, 1, new[] { 1, 1, 2, 2, 3, 3 }));
            return new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), new EnemyCatalog(enemies, new[] { EnemyTier.Easy }),
                new[] { C10000(), C10100() }, new BattleSetup(new[] { "10000", "10000", "10000", "10000", "10000" }, 4));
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
