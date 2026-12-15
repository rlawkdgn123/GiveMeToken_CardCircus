using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>N33 누적 방식(CARD_SET_1 1절·2절)으로 카탈로그 카드를 실제 전투에서 낸다. 기대값은 손으로 계산한 값이다.</summary>
    public sealed class CardSetIntegrationTests
    {
        // 주사위 면은 모두 같은 값(raw)이다. adjusted 길이가 카드의 k이고, hits는 타격 순서대로의 floor(눈 × 배율)이다.
        [TestCase("N1", new[] { 1, 3, 2, 5 }, new[] { 1, 6 }, new[] { 6 }, 3)]
        [TestCase("N2", new[] { 0, 3, 2, 5 }, new[] { 0, 6 }, new[] { 6 }, 3)]
        [TestCase("N3", new[] { 1, 2, 3, 4 }, new[] { 1, 2, 6 }, new[] { 6 }, 3)]
        [TestCase("N4", new[] { 1, 2, 3, 4 }, new[] { 1, 2, 3, 8 }, new[] { 8 }, 3)]
        [TestCase("N5", new[] { 5, 2, 3, 4 }, new[] { 10 }, new[] { 10 }, 3)]
        [TestCase("N6", new[] { 1, 4, 3, 5 }, new[] { 1, 8 }, new[] { 8 }, 3)]
        [TestCase("N7", new[] { 1, 2, 3, 5 }, new[] { 1, 2, 3, 5 }, new[] { 0, 1, 1, 3 }, 3)]
        [TestCase("S1", new[] { 1, 2, 3, 4 }, new[] { 1, 4, 6, 8 }, new[] { 0, 2, 4, 5 }, 4)]
        [TestCase("S2", new[] { 1, 3, 4, 4 }, new[] { 1, 6, 4, 8 }, new[] { 4, 6 }, 4)]
        [TestCase("S3", new[] { 1, 3, 4, 5 }, new[] { 1, 6 }, new[] { 1, 6 }, 4)]
        public void CatalogCardRollsOnlyItsDiceAndAppliesEachHitWithItsOwnFloor(string id, int[] raw, int[] adjusted,
            int[] hits, int cost)
        {
            var card = CatalogCard(id);
            var battle = StartBattle(card, raw);
            var result = battle.PlayCard(0);

            Assert.That(card.Name, Is.Not.EqualTo(id));
            Assert.That(result.CardDiceCount, Is.EqualTo(adjusted.Length));
            Assert.That(result.PlayerRolls, Is.EqualTo(raw.Take(adjusted.Length).Select(value => new BigInteger(value))));
            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(adjusted.Select(value => new BigInteger(value))));
            Assert.That(result.CardHits.Select(hit => hit.Damage), Is.EqualTo(hits.Select(value => new BigInteger(value))));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(hits.Sum())));
            Assert.That(result.CardStoppedEarly, Is.False);
            Assert.That(result.PaidCost, Is.EqualTo(cost));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(30 - cost)));
        }

        [TestCase("N1", 2, 3, 4, 5, 3)]
        [TestCase("N2", 1, 3, 4, 5, 3)]
        [TestCase("S1", 2, 2, 3, 4, 6)]
        [TestCase("S2", 2, 3, 3, 4, 5)]
        public void UnmetConditionsLeaveRollsUnchanged(string id, int first, int second, int third, int fourth, int damage)
        {
            var battle = StartBattle(CatalogCard(id), new[] { first, second, third, fourth });
            var result = battle.PlayCard(0);

            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(result.PlayerRolls));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(damage)));
        }

        [Test]
        public void BaseCardRollsDieOneAndAddsTheBossBonusToThatHit()
        {
            var combat = CombatDataLoader.LoadDefault();
            Assert.That(combat.BaseCard.DiceCount, Is.EqualTo(1));
            var result = StartBattle(combat.BaseCard, new[] { 5, 1, 1, 1 }).PlayCard(0);

            Assert.That(result.PlayerRolls, Is.EqualTo(new BigInteger[] { 5 }));
            Assert.That(result.CardHits.Select(hit => (hit.DieNumber, hit.Face, hit.Damage)),
                Is.EqualTo(new[] { (1, new BigInteger(5), new BigInteger(13)) }));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(13)));
        }

        [Test]
        public void KillingHitEndsTheCardWithoutRollingOrRerollingTheRemainingDice()
        {
            var combat = CombatDataLoader.LoadDefault();
            var enemy = new EnemyDefinition("early-kill", 1, EnemyTier.Easy, 3, 2, 1, Enumerable.Repeat(1, 6));
            var dice = new[]
            {
                new SixSidedDie(1, 5, 5, 5, 5, 5), Flat(2), Flat(1), Flat(1)
            };
            // 1번만 굴린다(인덱스 1 → 5, 최솟값이 아니라 재굴림 없음). 2번은 굴리면 늘 최솟값이라 재굴림이 걸렸을 주사위다.
            var random = new ScriptedRandom(1);
            var battle = BattleState.Start(combat, enemy, dice, random, 10,
                deck: new[] { CatalogCard("S3"), combat.BaseCard, combat.BaseCard, combat.BaseCard },
                startingRerollStacks: 2);

            var result = battle.PlayCard(0);

            Assert.That(result.CardDiceCount, Is.EqualTo(2));
            Assert.That(result.PlayerRolls, Is.EqualTo(new BigInteger[] { 5 }));
            Assert.That(result.AdjustedPlayerRolls, Is.EqualTo(new BigInteger[] { 5 }));
            Assert.That(result.CardHits.Select(hit => hit.Damage), Is.EqualTo(new BigInteger[] { 5 }));
            Assert.That(result.CardStoppedEarly, Is.True);
            Assert.That(result.Rerolls, Is.Empty);
            Assert.That(battle.RemainingRerollStacks, Is.EqualTo(2));
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            // 오버킬·보상은 카드 단위(T71): 카드 총 피해 5 > 카드 시작 인력 3 → (3 + 5) × 1.0 = 8.
            Assert.That(result.DidOverkill, Is.True);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(8)));
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            Assert.That(battle.PlayerHealth, Is.EqualTo(new BigInteger(30 - 4 + 8)));
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void BossPhaseIsCheckedAfterEachHitAndTheCountDropsOncePerCard()
        {
            var combat = CombatDataLoader.LoadDefault();
            var boss = combat.Enemies.Get(3, EnemyTier.Boss);
            Assert.That(boss.Manpower, Is.EqualTo(120));
            // S3: 1번 61(홀수) 타격 → 59(50% 이하, 전환: 남은 카운트 2 → 새 K 1). 2번 1 × 2 = 2 타격 → 57.
            // 카드가 끝나면 카운트를 한 번 줄여 0 → 전환된 공격 주사위 2개로 공격(5 + 5).
            var random = new ScriptedRandom(0, 0, 0, 0);
            var battle = BattleState.Start(combat, boss, new[] { Flat(61), Flat(1), Flat(0), Flat(0) }, random, 10,
                deck: new[] { CatalogCard("S3"), combat.BaseCard, combat.BaseCard, combat.BaseCard });

            var result = battle.PlayCard(0);

            Assert.That(result.CardHits.Select(hit => hit.Damage), Is.EqualTo(new BigInteger[] { 61, 2 }));
            Assert.That(result.PhaseTransition, Is.Not.Null);
            Assert.That(result.PhaseTransition.PreviousRemainingCount, Is.EqualTo(2));
            Assert.That(result.PhaseTransition.CurrentRemainingCount, Is.EqualTo(1));
            Assert.That(battle.EnemyManpower, Is.EqualTo(new BigInteger(57)));
            Assert.That(result.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 5, 5 }));
            Assert.That(result.EnemyDamage, Is.EqualTo(new BigInteger(10)));
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(boss.BossPhase.CardsPerAction));
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void PhaseCrossedByAnEarlierHitIsReportedEvenWhenALaterHitOfTheSameCardWins()
        {
            var combat = CombatDataLoader.LoadDefault();
            var boss = combat.Enemies.Get(2, EnemyTier.Boss);
            Assert.That(boss.Manpower, Is.EqualTo(72));
            // S3: 1번 37 → 35(50% 이하라 전환). 2번 20 × 2 = 40 → -5로 승리. 카드 총 피해 77 > 72라 오버킬.
            var random = new ScriptedRandom(0, 0);
            var battle = BattleState.Start(combat, boss, new[] { Flat(37), Flat(20), Flat(0), Flat(0) }, random, 10,
                deck: new[] { CatalogCard("S3"), combat.BaseCard, combat.BaseCard, combat.BaseCard });

            var result = battle.PlayCard(0);

            Assert.That(result.PhaseTransition, Is.Not.Null);
            Assert.That(result.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(result.CardDamage, Is.EqualTo(new BigInteger(77)));
            Assert.That(result.DidOverkill, Is.True);
            Assert.That(result.VictoryReward, Is.EqualTo(new BigInteger(72 + 5)));
            Assert.That(result.EnemyAttacked, Is.False);
            Assert.That(random.Remaining, Is.Zero);
        }

        [Test]
        public void ShopOffersRealCatalogCardsAndReceiptSuppliesThePlayableDefinition()
        {
            var data = SimulationDataLoader.LoadDefault();
            var settings = data.Settings.Shop;
            Assert.That(settings.Cards.Products.Count(product => product.Tier == ShopCardTier.Normal), Is.EqualTo(7));
            Assert.That(settings.Cards.Products.Count(product => product.Tier == ShopCardTier.Strong), Is.EqualTo(3));

            var shop = new ShopState(settings, 1, data.StartingDice("basic"), new Random(25));
            var offer = shop.CardOffers.First();
            Assert.That(shop.TryPurchaseCard(offer, 10, out var receipt), Is.True);
            Assert.That(receipt.Card, Is.SameAs(offer.Product.Card));
            Assert.That(receipt.Cost, Is.EqualTo(offer.Product.Tier == ShopCardTier.Normal ? 6 : 10));

            var battle = StartBattle(receipt.Card, new[] { 1, 2, 3, 4 });
            Assert.That(battle.PlayCard(0).Card.Definition, Is.SameAs(receipt.Card));
        }

        private static CardDefinition CatalogCard(string id) =>
            SimulationDataLoader.LoadDefault().Settings.Shop.Cards.Products.Single(product => product.Card.Id == id).Card;

        private static SixSidedDie Flat(int value) => new SixSidedDie(Enumerable.Repeat(value, SixSidedDie.FaceCount));

        private static BattleState StartBattle(CardDefinition card, int[] raw)
        {
            var combat = CombatDataLoader.LoadDefault();
            var dice = raw.Select(Flat);
            var deck = new[] { card, combat.BaseCard, combat.BaseCard, combat.BaseCard };
            return BattleState.Start(combat, combat.Enemies.Get(3, EnemyTier.Elite), dice, new Random(31),
                leverageTenths: 10, baseCardFaceBonus: 8, deck: deck);
        }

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
