using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using NUnit.Framework;
using C = Game.Core.Combat.CardCondition;
using F = Game.Core.Combat.CardEffect;
using O = Game.Core.Combat.CardOp;
using V = Game.Core.Combat.CardValue;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 방어도 규칙(T99, CARD_SET_1 6-2)을 실제 전투(BattleState)로 확인한다: PlayerBlock이 다음 적 행동의 피해를 먼저 막고 행동이 끝나면 0,
    /// EnemyBlock이 적 행동 시작 때 0이 되고 플레이어의 피해를 인력보다 먼저 막음, 오버킬 = 카드의 막히지 않은 피해 합 &gt; 카드 시작 인력,
    /// 적 사망 즉시 카드 종료, 보스 강화(T7)가 10000 피해와 10100 방어도에 같은 값.
    /// </summary>
    public sealed class BlockRulesTests
    {
        // ───────────── PlayerBlock ─────────────

        [Test]
        public void GuardResultsStackIntoPlayerBlockAcrossCardsAndStayUntilTheEnemyActs()
        {
            var combat = BattleKit.Combat();
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 3, face: 2), BattleKit.FlatDice(4), deck: Guards(combat, 4));

            var first = battle.PlayCard(0);
            Assert.That(first.CardBlockGained, Is.EqualTo(new BigInteger(4)));
            Assert.That(first.PlayerBlockAfterCard, Is.EqualTo(new BigInteger(4)));
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(4)));

            var second = battle.PlayCard(0);
            Assert.That(second.CardBlockGained, Is.EqualTo(new BigInteger(4)));
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(8)), "block carries over between the player's cards");
            Assert.That(battle.EnemyBlock, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(1000)), "a guard die never damages the enemy");
        }

        [Test]
        public void PlayerBlockBlocksTheWholeEnemyHitAndIsResetAfterTheEnemyAction()
        {
            var combat = BattleKit.Combat();
            // 적 행동: 한 번에 주사위 1개(면 2), 레버리지 1.1 → ceil(2 × 1.1) = 3. 방어도 4가 전부 막고, 행동 뒤 0.
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 1, face: 2), BattleKit.FlatDice(4), leverage: 11, deck: Guards(combat, 4));

            var result = battle.PlayCard(0);

            Assert.That(result.EnemyAttacked, Is.True);
            Assert.That(result.EnemyHitTotal, Is.EqualTo(new BigInteger(2)));
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(3)), "ceil(S × L) is what the block faces");
            Assert.That(result.EnemyBlockedByPlayer, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.EnemyHealthLost, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.PlayerBlockAfterCard, Is.EqualTo(new BigInteger(4)), "before the enemy acted");
            Assert.That(result.PlayerBlockAfter, Is.EqualTo(BigInteger.Zero), "reset after the action, the unused 1 is gone");
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(BattleKit.StartingHealth - 3)), "only the cost was paid");
            Assert.That(battle.IncomingDamage, Is.EqualTo(BigInteger.Zero), "damage taken = health lost");
        }

        [Test]
        public void PlayerBlockBlocksFirstAndTheRestHitsHealthThenTheBlockIsReset()
        {
            var combat = BattleKit.Combat();
            // 4 × 1.5 = 6. 방어도 3 → 막은 3, 체력 3.
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 1, face: 4), BattleKit.FlatDice(3), leverage: 15, deck: Guards(combat, 4));

            var result = battle.PlayCard(0);

            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(6)));
            Assert.That(result.EnemyBlockedByPlayer, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.EnemyHealthLost, Is.EqualTo(new BigInteger(3)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(BattleKit.StartingHealth - 3 - 3)));
            Assert.That(battle.IncomingDamage, Is.EqualTo(new BigInteger(3)));
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero));

            // 다음 적 행동에는 이월되지 않는다.
            var pass = battle.Pass();
            Assert.That(pass.EnemyBlockedByPlayer, Is.EqualTo(BigInteger.Zero));
            Assert.That(pass.EnemyHealthLost, Is.EqualTo(new BigInteger(6)));
        }

        [Test]
        public void PassMakesTheEnemyActAtOnceAndFacesTheCurrentPlayerBlock()
        {
            var combat = BattleKit.Combat();
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 3, face: 5, diceCount: 2), BattleKit.FlatDice(2), deck: Guards(combat, 4));
            battle.PlayCard(0);
            battle.PlayCard(0);
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(4)));

            var pass = battle.Pass();

            Assert.That(pass.EnemyHitTotal, Is.EqualTo(new BigInteger(10)));
            Assert.That(pass.EnemyBlockedByPlayer, Is.EqualTo(new BigInteger(4)));
            Assert.That(pass.EnemyHealthLost, Is.EqualTo(new BigInteger(6)));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(BattleKit.StartingHealth - 6 - 6)));
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void AnEnemyActionThatKillsThroughTheBlockEndsTheBattleAndStillResetsTheBlock()
        {
            var combat = BattleKit.Combat();
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 1, face: 5, diceCount: 3), BattleKit.FlatDice(1), deck: Guards(combat, 4), health: 8);

            var result = battle.PlayCard(0); // 체력 8 - 3 = 5, 방어도 1, 적 15 → 막은 1, 체력 14 감소

            Assert.That(result.EnemyBlockedByPlayer, Is.EqualTo(BigInteger.One));
            Assert.That(result.EnemyHealthLost, Is.EqualTo(new BigInteger(14)));
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Dead));
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero));
        }

        // ───────────── EnemyBlock ─────────────

        [Test]
        public void EnemyCardsBuildEnemyBlockFromZeroAndPlayerDamageHitsItBeforeManpower()
        {
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1), TestCards.G(2)));
            // 적 행동: 면 5, 카드 20000(수 2개) → EnemyBlock 10, 타격 없음. 패스로 행동시킨다.
            var spec = BattleKit.DeckSpec(5, new[] { "20000", "20000" }, refill: 5);
            var battle = Start(combat, BattleKit.DeckEnemy(30, spec), BattleKit.FlatDice(3), deck: Attacks(combat, 4));

            var pass = battle.Pass();
            Assert.That(pass.EnemyBlockGained, Is.EqualTo(new BigInteger(10)));
            Assert.That(pass.EnemyBlockAfter, Is.EqualTo(new BigInteger(10)));
            Assert.That(pass.EnemyTurn.EnemyBlockAfter, Is.EqualTo(new BigInteger(10)));
            Assert.That(pass.EnemyHitTotal, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(10)));

            // 3 피해 3번 → 방어도 10 → 7 → 4 → 1, 인력은 그대로.
            for (int index = 0; index < 3; index++)
            {
                var result = battle.PlayCard(0);
                Assert.That(result.CardBlocked, Is.EqualTo(new BigInteger(3)));
                Assert.That(result.CardUnblocked, Is.EqualTo(BigInteger.Zero));
                Assert.That(result.EnemyBlockAfterCard, Is.EqualTo(new BigInteger(10 - 3 * (index + 1))));
                Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(30)));
            }

            // 네 번째: 방어도 1이 1을 막고 2가 인력을 깎는다.
            var fourth = battle.PlayCard(0);
            Assert.That(fourth.CardBlocked, Is.EqualTo(BigInteger.One));
            Assert.That(fourth.CardUnblocked, Is.EqualTo(new BigInteger(2)));
            Assert.That(battle.EnemyBlock, Is.EqualTo(BigInteger.Zero));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(28)));
        }

        [Test]
        public void EnemyBlockIsResetWhenTheNextEnemyActionStartsThenRebuilt()
        {
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1)));
            // 카드 하나 면 4 → 행동마다 방어도 4. 리필 1이라 카드 한 장마다 적이 행동한다.
            var spec = BattleKit.DeckSpec(4, new[] { "20000", "20000" }, refill: 1);
            var battle = Start(combat, BattleKit.DeckEnemy(100, spec), BattleKit.FlatDice(1), deck: Attacks(combat, 4));

            battle.Pass();
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(4)));

            var attack = battle.PlayCard(0); // 방어도 4 중 1을 막고 3 남음 → 카운트가 0이 되어 적 행동 → 0에서 다시 4
            Assert.That(attack.CardBlocked, Is.EqualTo(BigInteger.One));
            Assert.That(attack.EnemyBlockAfterCard, Is.EqualTo(new BigInteger(3)), "right after the card");
            Assert.That(attack.EnemyAttacked, Is.True);
            Assert.That(attack.EnemyBlockGained, Is.EqualTo(new BigInteger(4)));
            Assert.That(attack.EnemyBlockAfter, Is.EqualTo(new BigInteger(4)), "reset to 0 at the action start, then built again, the 3 left is not carried");
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(4)));
        }

        [Test]
        public void AttackDiceEnemiesNeverHaveBlock()
        {
            var combat = BattleKit.Combat();
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 1), BattleKit.FlatDice(2), deck: Attacks(combat, 4));
            var result = battle.PlayCard(0);
            Assert.That(battle.EnemyBlock, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.EnemyBlockGained, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.CardBlocked, Is.EqualTo(BigInteger.Zero));
        }

        // ───────────── 오버킬 ─────────────

        [Test]
        public void OverkillCountsOnlyTheUnblockedDamageOfTheCardAgainstTheManpowerAtTheCardStart()
        {
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1)));
            // 적 방어도 5, 인력 9. 14 피해 → 막힌 5, 안 막힌 9 = 인력 9 → 쓰러뜨리지만 오버킬이 아니다(막힌 양은 세지 않는다).
            var spec = BattleKit.DeckSpec(5, new[] { "20000", "20000" }, refill: 3);
            var battle = Start(combat, BattleKit.DeckEnemy(9, spec), BattleKit.FlatDice(12), baseBonus: 2, deck: Attacks(combat, 4));
            battle.Pass();
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(5)));

            var result = battle.PlayCard(0);

            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(14)), "12 + the base card bonus 2");
            Assert.That(result.CardBlocked, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.CardUnblocked, Is.EqualTo(new BigInteger(9)));
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.DidOverkill, Is.False, "total 14 > 9 would be an overkill, unblocked 9 is not");
            Assert.That(battle.DidOverkill, Is.False);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(9)), "initial manpower 9 × 1.0, no overkill reward");
        }

        [Test]
        public void OverkillRewardIsPaidWhenTheUnblockedDamageExceedsTheManpower()
        {
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1)));
            var spec = BattleKit.DeckSpec(5, new[] { "20000", "20000" }, refill: 3);
            var battle = Start(combat, BattleKit.DeckEnemy(9, spec), BattleKit.FlatDice(13), leverage: 10, deck: Attacks(combat, 4));
            battle.Pass(); // 적 방어도 5

            var result = battle.PlayCard(0); // 13 → 막힌 5, 안 막힌 8 < 9: 아직 살아 있다
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Ongoing));
            Assert.That(battle.EnemyManpower, Is.EqualTo(BigInteger.One));

            var kill = battle.PlayCard(0); // 방어도 0, 13 안 막힌 피해 > 인력 1
            Assert.That(kill.CardBlocked, Is.EqualTo(BigInteger.Zero));
            Assert.That(kill.CardUnblocked, Is.EqualTo(new BigInteger(13)));
            Assert.That(kill.DidOverkill, Is.True);
            Assert.That(kill.VictoryReward, Is.EqualTo(new BigInteger(9 + 5)), "initial manpower + overkill reward 5");
        }

        // ───────────── 적 사망 즉시 종료 ─────────────

        [Test]
        public void TheEnemyDyingEndsTheCardAtOnceWithoutRollingOrRunningLaterDiceAndAfterEffects()
        {
            var twoHits = TestCards.Normal("20400", TestCards.A(1), TestCards.A(2, F.After(null, O.ExtraBlock(5))));
            var combat = BattleKit.Combat(twoHits);
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0) → 지금 (0,0,0).
            // 앞의 0, 0은 카드를 낼 때의 버린 더미 섞기(덱이 4장이라 드로우 더미가 비어 있다, 새 드로우 규칙), 마지막이 1번 주사위 굴림.
            var random = new ScriptedRandom(0, 0, 0);
            var battle = BattleKit.Start(combat, BattleKit.DiceEnemy(3, 2), BattleKit.FlatDice(5), random, 10,
                deck: Enumerable.Repeat(twoHits, 4));

            var result = battle.PlayCard(0);

            Assert.That(result.Evaluation.Entries.Count, Is.EqualTo(1), "only die 1 was processed");
            Assert.That(result.CardStoppedEarly, Is.True);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.DidOverkill, Is.True, "5 unblocked > 3");
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(8)), "3 + 5");
            Assert.That(battle.PlayerBlock, Is.EqualTo(BigInteger.Zero), "the after effect did not run");
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void AnEnemyThatSurvivesThroughBlockLetsTheWholeCardRun()
        {
            var twoHits = TestCards.Normal("20400", TestCards.A(1), TestCards.A(2));
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1)), twoHits);
            var spec = BattleKit.DeckSpec(8, new[] { "20000", "20000" }, refill: 3);
            var battle = BattleKit.Start(combat, BattleKit.DeckEnemy(10, spec), BattleKit.FlatDice(6), new ConstantRandom(), 10,
                deck: Enumerable.Repeat(twoHits, 4));
            battle.Pass(); // 적 방어도 8

            var result = battle.PlayCard(0);

            Assert.That(result.CardStoppedEarly, Is.False);
            Assert.That(result.Evaluation.Entries.Count, Is.EqualTo(2));
            Assert.That(result.CardBlocked, Is.EqualTo(new BigInteger(8)), "6 + 2 of the second hit");
            Assert.That(result.CardUnblocked, Is.EqualTo(new BigInteger(4)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(6)));
        }

        // ───────────── 보스 전환 ─────────────

        [Test]
        public void BossPhaseIsOnlyCheckedWhenTheUnblockedDamageActuallyReducesManpower()
        {
            var combat = BattleKit.Combat(TestCards.Normal("20000", TestCards.G(1), TestCards.G(2)));
            // 인력 100, 전환 50 %. 적 방어도 10 + 10 = 20(면 10).
            var spec = BattleKit.DeckSpec(10, new[] { "20000", "20000" }, refill: 8);
            var enemy = BattleKit.DeckEnemy(100, spec, new BossPhase(50, 2, 1));
            var battle = Start(combat, enemy, BattleKit.FlatDice(20), deck: Attacks(combat, 4));
            battle.Pass();
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(20)));

            var blockedOnly = battle.PlayCard(0); // 20 피해가 방어도 20에 전부 막힘 → 인력 100 그대로
            Assert.That(blockedOnly.CardUnblocked, Is.EqualTo(BigInteger.Zero));
            Assert.That(blockedOnly.PhaseTransition, Is.Null);
            Assert.That(battle.IsBossPhaseActive, Is.False);

            var through = battle.PlayCard(0); // 안 막힌 20 → 80
            Assert.That(through.PhaseTransition, Is.Null);
            var half = battle.PlayCard(0); // 60
            var cross = battle.PlayCard(0); // 40 ≤ 50 → 전환
            Assert.That(half.PhaseTransition, Is.Null);
            Assert.That(cross.PhaseTransition, Is.Not.Null);
            Assert.That(battle.IsBossPhaseActive, Is.True);
        }

        // ───────────── 보스 강화(T7) ─────────────

        [TestCase(0, 6, 6)]
        [TestCase(2, 8, 8)]
        public void TheBossBonusIsAddedToTheBasicAttackDamageAndTheBasicGuardBlockButNotToOtherCards(int bonus, int attack, int block)
        {
            var other = TestCards.Normal("10002", TestCards.A(1));
            var combat = BattleKit.Combat(other);
            var battle = Start(combat, BattleKit.DiceEnemy(1000, 5), BattleKit.FlatDice(6), baseBonus: bonus,
                deck: new[] { combat.GetCard("10000"), combat.GetCard("10100"), other, other });

            // 새 드로우 규칙: 카드를 낼 때마다 손패가 통째로 바뀌므로 낼 카드를 손패 위치가 아닌 id로 찾는다.
            var attackResult = battle.PlayCard(IndexOf(battle, "10000"));
            Assert.That(attackResult.CardDamage, Is.EqualTo(new BigInteger(attack)), "10000: the eye 6 + the bonus");
            var guardResult = battle.PlayCard(IndexOf(battle, "10100"));
            Assert.That(guardResult.CardBlockGained, Is.EqualTo(new BigInteger(block)), "10100: the eye 6 + the same bonus");
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(block)));
            var otherResult = battle.PlayCard(IndexOf(battle, "10002"));
            Assert.That(otherResult.CardDamage, Is.EqualTo(new BigInteger(6)), "a shop card is never boosted");
        }

        [Test]
        public void AnEnemyCardUsingTheOpponentBlockReadsThePlayerBlockThatIsNotYetReduced()
        {
            // 적 카드 10006 비슷한 식: 공 1개 + 추가 피해 = 상대 방어도. 적 턴 중 PlayerBlock은 아직 깎이지 않은 값이다.
            var reader = TestCards.Normal("10006", TestCards.A(1, F.After(null, O.ExtraDamage(V.Block(CardBlockSide.Opponent)))));
            var combat = BattleKit.Combat(reader);
            var spec = BattleKit.DeckSpec(2, new[] { "10006", "10006" }, refill: 1);
            var battle = Start(combat, BattleKit.DeckEnemy(1000, spec), BattleKit.FlatDice(7), deck: Guards(combat, 4));

            var result = battle.PlayCard(0); // 방어도 7, 적 행동: 2 + 7 = 9 → 막은 7, 체력 2

            Assert.That(result.EnemyHitTotal, Is.EqualTo(new BigInteger(9)));
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(9)));
            Assert.That(result.EnemyBlockedByPlayer, Is.EqualTo(new BigInteger(7)));
            Assert.That(result.EnemyHealthLost, Is.EqualTo(new BigInteger(2)));
        }

        // ───────────── 고정 ─────────────

        private static BattleState Start(CombatData combat, EnemyDefinition enemy, Game.Core.Dice.SixSidedDie[] dice,
            int leverage = 10, int baseBonus = 0, CardDefinition[] deck = null, int health = BattleKit.StartingHealth) =>
            BattleKit.Start(combat, enemy, dice, new ConstantRandom(), leverage, startingHealth: health,
                baseCardFaceBonus: baseBonus, deck: deck);

        private static int IndexOf(BattleState battle, string cardId) =>
            battle.Hand.ToList().FindIndex(card => card.Definition.Id == cardId);

        private static CardDefinition[] Guards(CombatData combat, int count) =>
            Enumerable.Repeat(combat.GetCard("10100"), count).ToArray();

        private static CardDefinition[] Attacks(CombatData combat, int count) =>
            Enumerable.Repeat(combat.GetCard("10000"), count).ToArray();
    }
}
