using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    // T132(기획 D-006): 벤치마크 봇의 카드 점수 = 기대 피해 + min(기대 방어도, 아직 안 막힌 기대 피해), 고를 때마다 그 순간 상태로 다시 계산.
    // 플레이어 주사위는 1번 3, 2번 2. 카드는 모두 비용 3(비용 안전·무료 피해 규칙은 기존 CombatBenchmarkTests 몫).
    //   atk = 공(1번 주사위): 피해 3, 방어도 0      grd = 수 두 칸(1·2번): 피해 0, 방어도 5      mix = 공(1번)+수(2번): 피해 3, 방어도 2
    public sealed class CombatBenchmarkPolicyTests
    {
        private static readonly BigInteger Scale = CardExpectation.Scale;
        private static readonly CardDefinition Atk = Normal("t-atk", A(1));
        private static readonly CardDefinition Grd = Normal("t-grd", G(1), G(2));
        private static readonly CardDefinition Mix = Normal("t-mix", A(1), G(2));
        private static readonly CardDefinition EnemyHit = Normal("e-hit", A(1)); // 적 카드: 1번 주사위 눈만큼 타격

        // ---------- 점수 = 기대 피해 + min(기대 방어도, 아직 안 막힌 기대 피해) ----------

        [Test]
        public void WithoutAForecastedHitAGuardCardScoresOnlyItsDamage()
        {
            var (policy, battle) = Setup(Hand(Grd, Atk, Mix, Grd), enemyFace: 0);

            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(BigInteger.Zero));
            Assert.That(policy.Score(Grd, battle), Is.EqualTo(BigInteger.Zero), "a pure guard card is worth nothing when nothing is coming");
            Assert.That(policy.Score(Atk, battle), Is.EqualTo(3 * Scale));
            Assert.That(policy.Score(Mix, battle), Is.EqualTo(3 * Scale), "damage 3 + min(block 2, 0)");
            Assert.That(policy.ChooseCard(battle), Is.EqualTo(1), "the attack card; the mix card ties on score and damage, so the earlier pick stays");
        }

        [TestCase(10, 5)]  // 예고 타격 10: 방어도가 상한(10) 아래라 5점 전부
        [TestCase(2, 2)]   // 예고 타격 2: 방어도 5가 2로 깎인다
        [TestCase(0, 0)]   // 예고 타격 0: 방어도는 0점
        public void ABlockIsWorthAtMostTheHitThatIsStillComing(int enemyFace, int expectedGuardScore)
        {
            var (policy, battle) = Setup(Hand(Grd, Atk, Grd, Atk), enemyFace);

            Assert.That(policy.Score(Grd, battle), Is.EqualTo(expectedGuardScore * Scale));
            Assert.That(policy.Score(Atk, battle), Is.EqualTo(3 * Scale), "damage is never capped");
            Assert.That(policy.ChooseCard(battle), Is.EqualTo(expectedGuardScore > 3 ? 0 : 1),
                "the guard card wins only while its capped block beats the attack's 3 damage");
        }

        [Test]
        public void ATieOnScorePicksTheCardWithMoreExpectedDamage()
        {
            // 예고 타격 10: 수 카드 5점, 혼합 카드 3 + 2 = 5점으로 같다 → 피해가 큰 혼합 카드(손패 앞쪽 수 카드를 제침).
            var (policy, battle) = Setup(Hand(Grd, Atk, Mix, Atk), enemyFace: 10);

            Assert.That(policy.Score(Grd, battle), Is.EqualTo(5 * Scale));
            Assert.That(policy.Score(Mix, battle), Is.EqualTo(5 * Scale));
            Assert.That(policy.ChooseCard(battle), Is.EqualTo(2));
        }

        // ---------- 레버리지 올림, 내 방어도 반영, 고를 때마다 다시 계산 ----------

        [TestCase(10, 3)]  // 3 × 1.0
        [TestCase(15, 5)]  // 3 × 1.5 = 4.5 → 올림 5
        [TestCase(20, 6)]
        public void TheForecastedHitIsScaledByLeverageAndRoundedUp(int leverageTenths, int expectedIncoming)
        {
            var (policy, battle) = Setup(Hand(Grd, Atk, Grd, Atk), enemyFace: 3, leverageTenths: leverageTenths);

            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(new BigInteger(expectedIncoming)));
        }

        [Test]
        public void AFractionalExpectedHitIsRoundedUpOnceForTheWholeForecast()
        {
            // 적 주사위 면 [0,1,1,2,2,3]: 평균 1.5. 예고 카드 한 장 기대 타격 1.5 → 올림 2.
            var faces = Enumerable.Range(0, 4).Select(_ => new[] { 0, 1, 1, 2, 2, 3 }).ToArray();
            var (policy, battle) = Setup(Hand(Grd, Atk, Grd, Atk), faces: faces);

            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(new BigInteger(2)));
        }

        [Test]
        public void ThePlayersBlockAlreadyUpIsSubtractedAndEveryChoiceIsRecomputed()
        {
            // 같은 정책·같은 손패 모양으로, 내 방어도가 0일 때와 5일 때(수 카드를 한 장 낸 뒤) 선택이 바뀌어야 한다 — 카드 id별 고정 점수가 아니다.
            var deck = new[] { Grd, Atk, Grd, Atk, Grd, Atk, Grd, Atk };
            var (policy, battle) = Setup(deck, enemyFace: 6, refill: 5);
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero));
            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(new BigInteger(6)));
            Assert.That(policy.ChooseCard(battle), Is.EqualTo(0), "block 5 (capped at 6) beats the 3 damage");

            battle.PlayCard(0); // 수 카드: 내 방어도 5, 손패는 다음 4장 [수, 공, 수, 공]으로 통째로 바뀐다
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(5)));
            Assert.That(battle.Hand.Select(card => card.Definition.Id), Is.EqualTo(new[] { "t-grd", "t-atk", "t-grd", "t-atk" }));
            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(BigInteger.One), "6 coming − 5 already blocked");
            Assert.That(policy.Score(Grd, battle), Is.EqualTo(Scale), "only 1 more is worth blocking");
            Assert.That(policy.ChooseCard(battle), Is.EqualTo(1), "now the attack card");
        }

        [Test]
        public void AnAlreadyCoveredForecastNeverGoesNegative()
        {
            var deck = new[] { Grd, Atk, Grd, Atk, Grd, Atk, Grd, Atk };
            var (policy, battle) = Setup(deck, enemyFace: 3, refill: 5);
            battle.PlayCard(0); // 방어도 5 ≥ 예고 3

            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(BigInteger.Zero));
            Assert.That(policy.Score(Grd, battle), Is.EqualTo(BigInteger.Zero));
        }

        // ---------- 덱 없는 옛 적, 안전 규칙 그대로 ----------

        [Test]
        public void ALegacyAttackDiceEnemyUsesTheAttackDiceMeanTimesTheirCount()
        {
            // 공격 주사위 2개, 눈 [0,0,0,6,6,6](평균 3) → 기대 타격 6.
            var enemy = new EnemyDefinition("legacy", 1, EnemyTier.Easy, 100, 3, 2, new[] { 0, 0, 0, 6, 6, 6 });
            var (policy, battle) = Setup(Hand(Grd, Atk, Grd, Atk), enemy: enemy);

            Assert.That(battle.EnemyDeck, Is.Null);
            Assert.That(policy.UnblockedExpectedDamage(battle), Is.EqualTo(new BigInteger(6)));
            Assert.That(policy.Score(Grd, battle), Is.EqualTo(5 * Scale));
        }

        [Test]
        public void TheCostSafetyRuleStillComesBeforeAnyScore()
        {
            // 체력 3: 비용 3 카드는 결제하면 죽으므로 안전한 싼 카드가 먼저(점수가 훨씬 낮아도).
            var cheap = new CardDefinition("t-cheap", CardTier.Normal, 1, 6, true, new[] { A(1) });
            var (policy, battle) = Setup(Hand(Atk, Mix, cheap, Grd), enemyFace: 10, health: 3);

            Assert.That(policy.ChooseCard(battle), Is.EqualTo(2));
        }

        // ---------- 고정 데이터 ----------

        private static CardDefinition[] Hand(params CardDefinition[] hand) =>
            hand.Concat(new[] { Atk, Atk }).ToArray(); // 시작 손패 4장 + 더미 2장(전투 시작 덱 순서 그대로: shuffleDeck = false)

        private static (CombatBenchmarkPolicy Policy, BattleState Battle) Setup(CardDefinition[] deck, int enemyFace = 0,
            int[][] faces = null, int leverageTenths = 10, int refill = 3, int health = 1000, EnemyDefinition enemy = null)
        {
            var data = BattleKit.Combat(Atk, Grd, Mix, EnemyHit);
            var dice = BattleKit.FlatDice(3, 2, 1, 1);
            enemy ??= new EnemyDefinition("deck-enemy", 1, EnemyTier.Easy, 1000, 3, 1, new[] { 1, 1, 1, 1, 1, 1 }, deck: new EnemyDeckSpec(
                faces ?? Enumerable.Range(0, 4).Select(_ => Enumerable.Repeat(enemyFace, 6).ToArray()).ToArray(),
                new[] { "e-hit", "e-hit" }, EnemyCardOrder.DeckOrder, EnemyRefillShape.Fixed, new[] { refill }, new[] { 1 }));
            var snapshot = new CombatBuildSnapshot(CombatBuildArchetype.BasicOnly, 1, 0, dice, deck);
            var policy = new CombatBenchmarkPolicy(data, snapshot, BigInteger.Zero);
            var battle = BattleKit.Start(data, enemy, dice, new Random(1), leverageTenths, startingHealth: health, deck: deck,
                enemyCards: id => id == "e-hit" ? EnemyHit : null);
            return (policy, battle);
        }
    }
}
