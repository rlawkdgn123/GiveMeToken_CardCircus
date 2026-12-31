using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 카탈로그 카드의 대표 사례(CARD_SET_1 6-7, W1의 TestCards 정의)를 평가기가 아니라 실제 전투(BattleState)에서 낸다:
    /// 플레이어 편의 굴림·방어도·피해·오버킬이 카드 결과와 이어지는지 본다. 카드별 평가 값 자체는 CardEvaluatorTests가,
    /// 103종 기대값은 W2의 데이터 테스트가 다룬다. 주사위 면은 모두 1~6이고 ScriptedRandom 값 = 눈 − 1이다.
    /// </summary>
    public sealed class CardSetIntegrationTests
    {
        private static SixSidedDie[] StandardDice() =>
            Enumerable.Repeat(new SixSidedDie(1, 2, 3, 4, 5, 6), 4).ToArray();

            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 눈 난수열 앞에 0, 0이 붙는다(예: 10004 눈 1,1,3 → 값 0,0,0,0,2).
        // 눈 순서대로 ScriptedRandom 값을 만든다(눈 − 1). 앞의 0, 0은 4장 덱의 첫 카드를 낼 때 하는 버린 더미 섞기(상한 3, 2)다:
        // 새 드로우 규칙은 평가보다 먼저 손패를 다시 뽑으므로 드로우 더미가 빈 덱은 주사위 굴림 전에 난수 2개를 쓴다.
        private static ScriptedRandom Rolls(params int[] eyes) => new ScriptedRandom(new[] { 0, 0 }.Concat(eyes.Select(eye => eye - 1)).ToArray());

        private static BattleState Battle(CardDefinition card, ScriptedRandom random, int manpower = 1000, int count = 9)
        {
            var combat = BattleKit.Combat(card);
            return BattleKit.Start(combat, BattleKit.DiceEnemy(manpower, count), StandardDice(), random, 10,
                deck: Enumerable.Repeat(card, 4));
        }

        [Test]
        public void Card10004ReusesItselfTwiceOnOnesAndTheBattleChargesItsCostOnce()
        {
            var random = Rolls(1, 1, 3);
            var battle = Battle(TestCards.C10004(), random);

            var result = battle.PlayCard(0);

            Assert.That(result.Evaluation.Uses.Select(use => use.Pass), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(5)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(995)));
            Assert.That(result.PaidCost, Is.EqualTo(3));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(BattleKit.StartingHealth - 3)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(8), "one card, one count");
            Assert.That(random.Remaining, Is.EqualTo(0));
        }

        [Test]
        public void Card20206GuardsFirstThenDealsExtraDamageFromTheBlockAndHalvesItAfterwards()
        {
            var battle = Battle(TestCards.C20206(), Rolls(2, 4));

            var result = battle.PlayCard(0);

            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(12)), "4 + extra damage 8");
            Assert.That(result.CardBlockGained, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.PlayerBlockAfterCard, Is.EqualTo(new BigInteger(4)), "ceil(8 / 2)");
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(4)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(988)));
        }

        [Test]
        public void Card30601ReusesItsLastDieOnceForEveryEarlierEyeBelowIt()
        {
            var battle = Battle(TestCards.C30601(), Rolls(2, 3, 5, 1, 6));

            var result = battle.PlayCard(0);

            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(12)), "5 + 1 + 6");
            Assert.That(result.CardBlockGained, Is.EqualTo(new BigInteger(5)), "2 + 3");
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.Evaluation.Uses.Count, Is.EqualTo(5));
        }

        [Test]
        public void Card40004ZeroDamageDiceStillCountAsDamageAndTheLostEyesFundTwoReuses()
        {
            var battle = Battle(TestCards.C40004(), Rolls(6, 6, 6, 4, 2, 5));

            var result = battle.PlayCard(0);

            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(11)));
            Assert.That(result.Evaluation.Uses.Select(use => use.Amount), Is.EqualTo(new BigInteger[] { 0, 0, 0, 4, 2, 5 }));
            Assert.That(result.Evaluation.Uses.Take(3).All(use => use.Kind == CardDieKind.Attack && use.HasResult), Is.True);
        }

        [Test]
        public void Card10009RandomDamageUsesTheBattleRandomAndIsBlockedByTheEnemyBlock()
        {
            // 난수: 플레이어 굴림 하나(0 → 눈 1, 결과 0으로 set), 무작위 피해 0~30에서 31 가지 중 17.
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0,17), 상한 (6,31) → 지금 (0,0,0,17), 상한 (3,2,6,31).
            var random = new ScriptedRandom(0, 0, 0, 17);
            var battle = Battle(TestCards.C10009(), random);

            var result = battle.PlayCard(0);

            Assert.That(random.Bounds, Is.EqualTo(new[] { 3, 2, 6, 31 }));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(17)));
            Assert.That(result.CardUnblocked, Is.EqualTo(new BigInteger(17)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(983)));
        }

        [Test]
        public void Card30005ReadsTheUnblockedDamageOfItsLastDieWhenTheEnemyHasBlock()
        {
            // 적 방어도 4(적 카드 20000 두 칸이 아니라 한 칸 4)를 만든 뒤, 3·3·5 → 3은 전부 막히고 3은 1 막히고 2 안 막히고 5는 안 막힘.
            var guard = TestCards.Normal("20000", TestCards.G(1));
            var combat = BattleKit.Combat(guard, TestCards.C30005());
            var spec = BattleKit.DeckSpec(4, new[] { "20000", "20000" }, refill: 5);
            // [C-005 난수 순서] 섞기가 굴림보다 먼저라 같은 시드(난수열)의 결과가 바뀐다. 이전 난수열 (0,2,2,4) → 지금 (0,0,0,2,2,4).
            var random = new ScriptedRandom(0, 0, 0, 2, 2, 4); // 적 행동의 굴림 하나(면 모두 4), 카드를 낼 때의 섞기 0, 0, 그 뒤 플레이어 눈 3, 3, 5
            var battle = BattleKit.Start(combat, BattleKit.DeckEnemy(1000, spec), StandardDice(), random, 10,
                deck: Enumerable.Repeat(combat.GetCard("30005"), 4));
            battle.Pass();
            Assert.That(battle.EnemyBlock, Is.EqualTo(new BigInteger(4)));

            var result = battle.PlayCard(0);

            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(11)));
            Assert.That(result.CardBlocked, Is.EqualTo(new BigInteger(4)));
            Assert.That(result.CardUnblocked, Is.EqualTo(new BigInteger(7)));
            Assert.That(result.CardBlockGained, Is.EqualTo(new BigInteger(5)), "the unblocked damage of the last die becomes block");
            Assert.That(battle.PlayerBlock, Is.EqualTo(new BigInteger(5)));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(993)));
        }

        [Test]
        public void AKillingHitInTheMiddleOfAMultiDiceCardEndsItAndPaysTheOverkillReward()
        {
            // 40004: 첫 사용 1~3번이 0이라 4번 주사위(4)에서야 피해. 인력 3이면 4번 첫 사용에서 쓰러지고 재사용·남은 단계는 없다.
            var random = Rolls(6, 6, 6, 4);
            var battle = Battle(TestCards.C40004(), random, manpower: 3, count: 3);

            var result = battle.PlayCard(0);

            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.CardStoppedEarly, Is.True, "the reuse and its after effect were left undone");
            Assert.That(result.DidOverkill, Is.True, "4 unblocked > 3");
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(8)), "3 + 5");
            Assert.That(random.Remaining, Is.EqualTo(0));
        }
    }
}
