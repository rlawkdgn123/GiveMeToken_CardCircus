using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 보스 전환(T71·T86)·승리 보상·카운터를 실제 BattleState로 확인한다(공격 주사위 보스, 손으로 만든 데이터라 헤드리스).
    /// 보스 데이터 값(Resources)은 BossDataTests가 Unity에서 확인한다.
    /// </summary>
    public sealed class BossBattleTests
    {
        private static EnemyDefinition Boss(int manpower, int cards, int diceCount, int phasePercent, int phaseCards, int phaseDice, int face) =>
            new EnemyDefinition("boss-test", 1, EnemyTier.Boss, manpower, cards, diceCount, Enumerable.Repeat(face, 6),
                bossPhase: new BossPhase(phasePercent, phaseCards, phaseDice), bossOf: 1);

        [Test]
        public void BossTwoIncreasesAttackDiceWithoutLengtheningTheCountAlreadyInProgress()
        {
            // 인력 72·카운트 2·공격 2개 → 전환 때 공격 3개(면 3). 1번째 카드로 18 → 54(전환 아님: 72 × 50 % = 36).
            var combat = BattleKit.Combat();
            var enemy = Boss(72, 2, 2, 50, 2, 3, face: 3);
            // 새 드로우 규칙: 손패가 통째로 바뀌므로 0번이 늘 공격 카드이도록 공격 카드만 든 덱을 쓴다.
            var battle = BattleKit.Start(combat, enemy, BattleKit.FlatDice(18, 0, 0, 0), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 6));

            var beforeThreshold = battle.PlayCard(0);
            Assert.That(beforeThreshold.PhaseTransition, Is.Null);
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(battle.CurrentAttackDiceCount, Is.EqualTo(2));

            var throughThreshold = battle.PlayCard(0); // 54 → 36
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
        }

        [Test]
        public void BossThreeAtExactHalfClampsBeforeCurrentCardAndTransitionsOnlyOnce()
        {
            // 인력 128, 전환 50 %: 64 이하. 첫 카드 64 피해 → 정확히 64(경계 포함) → 남은 카운트 2 → 새 K 1.
            var combat = BattleKit.Combat();
            var enemy = Boss(128, 2, 2, 50, 1, 2, face: 5);
            var dice = BattleKit.FlatDice(0, 0, 0, 0);
            dice[0] = new SixSidedDie(0, 0, 0, 0, 0, 64); // 첫 카드만 64, 둘째 카드는 0
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (5,0,0,0,0,0) → 지금 (0,0,5,0,0,0,0,0,0,0,0).
            // 새 드로우 규칙: 뽑기(버린 더미 섞기)가 굴림보다 먼저다. 첫 카드: 섞기 0, 0 → 1번 굴림 5(면 64) → 적 공격 0, 0.
            // 둘째 카드: 섞기(드로우 더미 1장 뒤 버린 더미 4장) 0, 0, 0 → 굴림 0 → 적 공격 0, 0.
            var random = new ScriptedRandom(0, 0, 5, 0, 0, 0, 0, 0, 0, 0, 0);
            var battle = BattleKit.Start(combat, enemy, dice, random, 10);

            var first = battle.PlayCard(0);
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(64)));
            Assert.That(first.PhaseTransition.PreviousRemainingCount, Is.EqualTo(2));
            Assert.That(first.PhaseTransition.CurrentRemainingCount, Is.EqualTo(1));
            Assert.That(first.EnemyDamage, Is.EqualTo(new BigInteger(10)));
            Assert.That(battle.CurrentCardsPerAction, Is.EqualTo(1));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));

            var second = battle.PlayCard(0); // 0 피해, 이미 전환했다
            Assert.That(second.PhaseTransition, Is.Null);
            Assert.That(second.EnemyAttacked, Is.True);
            Assert.That(second.EnemyDamage, Is.EqualTo(new BigInteger(10)));
            Assert.That(battle.CardsSubmitted, Is.EqualTo(2));
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(20)));
        }

        [Test]
        public void DefeatingHitDoesNotTriggerPhaseOrSpendAnEnemyRoll()
        {
            var combat = BattleKit.Combat();
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0) → 지금 (0,0,0).
            var random = new ScriptedRandom(0, 0, 0); // 앞의 0, 0은 카드를 낼 때의 버린 더미 섞기, 마지막이 플레이어 굴림 하나
            var enemy = Boss(72, 2, 2, 50, 2, 3, face: 3);
            var battle = BattleKit.Start(combat, enemy, BattleKit.FlatDice(73, 0, 0, 0), random, 10);
            var result = battle.PlayCard(0);

            Assert.That(result.PhaseTransition, Is.Null);
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(result.DidOverkill, Is.True);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(77)), "72 + overkill 5");
            Assert.That(battle.VictoryReward, Is.EqualTo(result.VictoryReward));
            Assert.That(battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(battle.CardsSubmitted, Is.EqualTo(1));
            Assert.That(random.Remaining, Is.EqualTo(0));
        }

        [Test]
        public void CountersTrackActualDamageAndOverkillAndPassDoesNotSubmitACard()
        {
            var combat = BattleKit.Combat();
            var enemy = new EnemyDefinition("counter-test", 1, EnemyTier.Easy, 10, 1, 1, Enumerable.Repeat(3, 6));
            // 새 드로우 규칙: 손패가 통째로 바뀌므로 0번이 늘 공격 카드이도록 공격 카드만 든 덱을 쓴다.
            var battle = BattleKit.Start(combat, enemy, BattleKit.FlatDice(6, 0, 0, 0), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(combat.GetCard("10000"), 6));

            battle.Pass();
            Assert.That(battle.CardsSubmitted, Is.EqualTo(0));
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(3)));
            battle.PlayCard(0); // 10 → 4, 카운트 0 → 적 공격 3
            var winning = battle.PlayCard(0);

            Assert.That(battle.CardsSubmitted, Is.EqualTo(2));
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(6)));
            Assert.That(battle.DidOverkill, Is.True, "6 unblocked > 4 left");
            Assert.That(battle.VictoryReward, Is.EqualTo(new BigInteger(15)), "10 + overkill 5");
            Assert.That(winning.VictoryReward, Is.EqualTo(battle.VictoryReward));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(30 - 3 - 3 - 3 - 3 + 15)), "two card costs, two enemy hits (3 + 3), reward");
        }
    }
}
