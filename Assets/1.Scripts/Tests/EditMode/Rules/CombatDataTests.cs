using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class CombatDataTests
    {
        [Test]
        public void DefaultResourcesLoadBalanceRowsCardCatalogAndStartingDeck()
        {
            var balance = CombatDataLoader.LoadDefault();
            Assert.That(balance.Rules.StartingHealth, Is.EqualTo(30));
            Assert.That(balance.Rules.MinimumLeverageTenths, Is.EqualTo(10));
            Assert.That(balance.Rules.MaximumLeverageTenths, Is.EqualTo(50));
            Assert.That(balance.Rules.LeverageStepTenths, Is.EqualTo(1));
            Assert.That(balance.Rules.BossFaceBonus, Is.EqualTo(2));

            // 카드 카탈로그 103장(상점 101 + 기본 2), 시작 덱 = 10000 ×3 + 10100 ×3(T120 새 드로우 규칙), 시작 손패 4장.
            Assert.That(balance.Cards.Count, Is.EqualTo(103));
            Assert.That(balance.BattleSetup.StartingDeck, Is.EqualTo(new[] { "10000", "10000", "10000", "10100", "10100", "10100" }));
            Assert.That(balance.BattleSetup.StartingDeckCount, Is.EqualTo(6));
            Assert.That(balance.BattleSetup.OpeningHandCount, Is.EqualTo(4));
            var basics = balance.Cards.Where(card => card.IsBasic).Select(card => card.Id).ToArray();
            Assert.That(basics, Is.EquivalentTo(new[] { "10000", "10100" }));
            Assert.That(balance.CreateStartingDeck().Select(card => card.Id), Is.EqualTo(balance.BattleSetup.StartingDeck));
            Assert.That(balance.GetCard("10000").Dice.Single().Kind, Is.EqualTo(CardDieKind.Attack));
            Assert.That(balance.GetCard("10100").Dice.Single().Kind, Is.EqualTo(CardDieKind.Guard));
            Assert.That(balance.GetCard("10000").Cost, Is.EqualTo(3));
            Assert.That(balance.GetCard("10000").Removable, Is.False);
            Assert.That(balance.Enemies.All.Count, Is.EqualTo(21), "12 general/elite rows + 9 boss rows (T86)");

            var elite = balance.Enemies.Get(3, EnemyTier.Elite);
            Assert.That(elite.Manpower, Is.EqualTo(70));
            Assert.That(elite.CardsPerAction, Is.EqualTo(2));
            Assert.That(elite.AttackDiceCount, Is.EqualTo(2));
            Assert.That(elite.AttackFaces, Is.EqualTo(new[] { 4, 5, 5, 6, 6, 7 }));
            Assert.That(elite.IsActionDueAfterCard(0), Is.False);
            Assert.That(elite.IsActionDueAfterCard(1), Is.False);
            Assert.That(elite.IsActionDueAfterCard(2), Is.True);
        }

        // T86: 보스 × 진입 순서 9행. 공격 면은 진입 순서의 원래 보스 면, 카운트 2, 공격 2개, 전환은 보스 고유.
        [TestCase(1, 1, 36)] [TestCase(1, 2, 90)] [TestCase(1, 3, 192)]
        [TestCase(2, 1, 29)] [TestCase(2, 2, 72)] [TestCase(2, 3, 154)]
        [TestCase(3, 1, 24)] [TestCase(3, 2, 60)] [TestCase(3, 3, 128)]
        public void BossRowsAreConstantsForEveryBossAtEveryEntryOrder(int boss, int order, int manpower)
        {
            var enemies = CombatDataLoader.LoadDefault().Enemies;
            var faces = new[] { null, new[] { 2, 3, 3, 4, 4, 5 }, new[] { 3, 4, 5, 5, 6, 6 }, new[] { 5, 6, 6, 7, 7, 8 } };
            var row = enemies.GetBoss(boss, order);

            Assert.That(row.Id, Is.EqualTo($"boss-{boss}-order-{order}"));
            Assert.That(row.Tier, Is.EqualTo(EnemyTier.Boss));
            Assert.That(row.Chapter, Is.EqualTo(order));
            Assert.That(row.BossOf, Is.EqualTo(boss));
            Assert.That(row.NameId, Is.EqualTo($"chapter-{boss}-boss"));
            Assert.That(row.Manpower, Is.EqualTo(manpower));
            Assert.That(row.CardsPerAction, Is.EqualTo(2));
            Assert.That(row.AttackDiceCount, Is.EqualTo(2));
            Assert.That(row.AttackFaces, Is.EqualTo(faces[order]));
            switch (boss)
            {
                case 1:
                    Assert.That(row.BossPhase, Is.Null);
                    break;
                case 2:
                    Assert.That((row.BossPhase.HealthThresholdPercent, row.BossPhase.CardsPerAction, row.BossPhase.AttackDiceCount),
                        Is.EqualTo((50, 2, 3)));
                    break;
                default:
                    Assert.That((row.BossPhase.HealthThresholdPercent, row.BossPhase.CardsPerAction, row.BossPhase.AttackDiceCount),
                        Is.EqualTo((50, 1, 2)));
                    break;
            }
            if (boss == order)
                Assert.That(enemies.Get(order, EnemyTier.Boss), Is.SameAs(row), "Get(n, Boss) is boss n entered n-th");
        }

        // N40: 적 덱 행은 다섯 축이 각자 독립 필드(dice / cards / order·chains·refill / counts / plays).
        [Test]
        public void EnemyDeckRowLoadsTheFiveAxesAsSeparateFields()
        {
            var text = UnityEngine.Resources.Load<UnityEngine.TextAsset>("CardCircus/CombatBalance").text;
            const string anchor = "\"id\": \"chapter-1-easy\",";
            Assert.That(text, Does.Contain(anchor));
            const string deck = "\"enemyDeck\": { \"dice\": [ { \"faces\": [0,1,3,3,4,4] }, { \"faces\": [0,1,3,3,4,4] }, " +
                "{ \"faces\": [0,1,3,3,4,4] }, { \"faces\": [0,1,3,3,4,4] } ], \"cards\": [\"a\", \"a\", \"b\"], " +
                "\"order\": \"Shuffle\", \"chains\": [ { \"from\": \"a\", \"to\": \"b\" } ], \"refill\": \"Cycle\", " +
                "\"counts\": [3, 4, 2], \"plays\": [1, 2] }, ";
            var asset = new UnityEngine.TextAsset(text.Replace(anchor, anchor + " " + deck));
            asset.name = "deck-row-test";
            var enemies = CombatDataLoader.Load(asset).Enemies;

            var row = enemies.Get(1, EnemyTier.Easy).Deck;
            Assert.That(row, Is.Not.Null);
            Assert.That(row.DiceFaces.All(die => die.SequenceEqual(new[] { 0, 1, 3, 3, 4, 4 })), Is.True);
            Assert.That(row.CardIds, Is.EqualTo(new[] { "a", "a", "b" }));
            Assert.That(row.Order, Is.EqualTo(EnemyCardOrder.Shuffle));
            Assert.That(row.Chains.Single().From, Is.EqualTo("a"));
            Assert.That(row.RefillShape, Is.EqualTo(EnemyRefillShape.Cycle));
            Assert.That(row.RefillValues, Is.EqualTo(new[] { 3, 4, 2 }));
            Assert.That(row.PlaysPerTurn, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(enemies.Get(1, EnemyTier.Medium).Deck, Is.Null, "rows without enemyDeck keep attack dice");
        }

        [Test]
        public void GeneralBattleDifficultyUsesCompletedGeneralBattles()
        {
            var enemies = CombatDataLoader.LoadDefault().Enemies;
            var tiers = Enumerable.Range(0, enemies.GeneralBattlesPerChapter)
                .Select(completed => enemies.GetForGeneralBattle(2, completed).Tier);

            Assert.That(tiers, Is.EqualTo(new[]
            {
                EnemyTier.Easy, EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Medium, EnemyTier.Hard
            }));
        }

        // 토론 15-4: 시작 덱 하한(시작 손패 + 1)은 전투 데이터 로드(BattleSetup 생성자)에서 걸린다. 상점 데이터(cardRemoval)는 읽지 않는다. Unity 전용.
        [Test]
        public void TheLoaderRejectsAStartingDeckOfFourWithAHandOfFourWithoutAnyShopData()
        {
            var text = UnityEngine.Resources.Load<UnityEngine.TextAsset>("CardCircus/CombatBalance").text;
            const string six = "\"startingDeck\": [\"10000\", \"10000\", \"10000\", \"10100\", \"10100\", \"10100\"]";
            Assert.That(text, Does.Contain(six));
            var four = new UnityEngine.TextAsset(text.Replace(six, "\"startingDeck\": [\"10000\", \"10000\", \"10000\", \"10100\"]"));
            four.name = "start-deck-4";

            Assert.Throws<System.ArgumentOutOfRangeException>(() => CombatDataLoader.Load(four));
            Assert.That(CombatDataLoader.LoadDefault().BattleSetup.StartingDeckCount, Is.EqualTo(6));
        }

        [Test]
        public void LeverageRoundsUpAfterScalingAndOnlyStrictOverkillAddsReward()
        {
            var rules = CombatDataLoader.LoadDefault().Rules;

            Assert.That(rules.ScaleEnemyAttack(3, 11), Is.EqualTo(new BigInteger(4)));
            Assert.That(rules.VictoryReward(12, 4, 4, 11), Is.EqualTo(new BigInteger(14)));
            Assert.That(rules.VictoryReward(12, 4, 5, 11), Is.EqualTo(new BigInteger(19)));
        }
    }
}
