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
            Assert.That(balance.Rules.MaximumLeverageTenths, Is.EqualTo(30));
            Assert.That(balance.Rules.LeverageRewardPercent, Is.EqualTo(50), "N52");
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
            Assert.That(balance.Enemies.All.Count, Is.EqualTo(45), "36 general/elite rows (3 packs x 3 orders x 4 tiers) + 9 boss rows (T86, N40-LIVE)");

            var elite = balance.Enemies.Get(1, 3, EnemyTier.Elite);
            Assert.That(elite.Manpower, Is.EqualTo(46));
            Assert.That(elite.CardsPerAction, Is.EqualTo(1));
            Assert.That(elite.AttackDiceCount, Is.EqualTo(2));
            Assert.That(elite.AttackFaces, Is.EqualTo(new[] { 4, 5, 5, 6, 6, 7 }));
            Assert.That(elite.IsActionDueAfterCard(0), Is.False);
            Assert.That(elite.IsActionDueAfterCard(1), Is.True);
            Assert.That(elite.IsActionDueAfterCard(2), Is.True);
        }

        // T86: 보스 × 진입 순서 9행. 공격 면은 진입 순서의 원래 보스 면, 첫 카운트는 덱 행의 첫 간격, 공격 2개, 전환은 보스 고유.
        [TestCase(1, 1, 40)] [TestCase(1, 2, 42)] [TestCase(1, 3, 130)]
        [TestCase(2, 1, 40)] [TestCase(2, 2, 42)] [TestCase(2, 3, 130)]
        [TestCase(3, 1, 40)] [TestCase(3, 2, 42)] [TestCase(3, 3, 130)]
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
            Assert.That(row.CardsPerAction, Is.EqualTo(row.Deck.Refill.ValueAt(0)));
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

        // N40: 적 덱 행은 다섯 축이 각자 독립 필드(dice / cards / order·chains·refill / counts / plays). 새 풀 행(pack > 0)은 id·nameId를 비워 두면
        // 4-1 규칙으로 만들고, 덱이 없는 행은 옛 공격 주사위 행으로 남는다(N40-LIVE 로더).
        [Test]
        public void EnemyDeckRowLoadsTheFiveAxesAsSeparateFieldsAndDerivesPackRowIds()
        {
            const string attack = "\"cardsPerAction\": 1, \"attackDiceCount\": 1, \"attackFaces\": [1,1,1,1,1,1]";
            const string deck = "\"enemyDeck\": { \"dice\": [ { \"faces\": [0,1,3,3,4,4] }, { \"faces\": [0,1,3,3,4,4] }, " +
                "{ \"faces\": [0,1,3,3,4,4] }, { \"faces\": [0,1,3,3,4,4] } ], \"cards\": [\"10000\", \"10100\"], " +
                "\"order\": \"Shuffle\", \"chains\": [ { \"from\": \"10000\", \"to\": \"10100\" } ], \"refill\": \"Cycle\", " +
                "\"counts\": [3, 4, 2], \"plays\": [1, 2] }";
            var json = "{ \"combatRules\": { \"startingHealth\": 30, \"minimumLeverageTenths\": 10, \"maximumLeverageTenths\": 50, " +
                "\"leverageStepTenths\": 1, \"overkillReward\": 5, \"bossFaceBonus\": 2 }, " +
                "\"battleSetup\": { \"startingDeck\": [\"10000\", \"10000\", \"10000\", \"10100\", \"10100\", \"10100\"], \"openingHandCount\": 4 }, " +
                "\"bossRewards\": { \"rerollStacks\": 1, \"innovationChoices\": 1 }, \"generalBattleOrder\": [\"Easy\"], \"enemies\": [ " +
                "{ \"pack\": 1, \"order\": 1, \"tier\": \"Easy\", \"manpower\": 5, " + attack + ", " + deck + " }, " +
                "{ \"id\": \"legacy-medium\", \"chapter\": 1, \"pack\": 1, \"tier\": \"Medium\", \"manpower\": 6, " + attack + " }, " +
                "{ \"id\": \"explicit-hard\", \"nameId\": \"explicit-name\", \"chapter\": 1, \"pack\": 1, \"tier\": \"Hard\", \"manpower\": 7, " + attack + " }, " +
                "{ \"pack\": 1, \"order\": 1, \"tier\": \"Elite\", \"manpower\": 8, " + attack + " }, " +
                "{ \"pack\": 1, \"order\": 1, \"tier\": \"Boss\", \"manpower\": 9, " + attack + " } ] }";
            var asset = new UnityEngine.TextAsset(json);
            asset.name = "deck-row-test";
            var cards = new[] { Game.Rules.Tests.TestCards.C10000(), Game.Rules.Tests.TestCards.C10100() };
            var loaded = CombatDataLoader.Load(asset, cards);
            Assert.That(loaded.Rules.LeverageRewardPercent, Is.EqualTo(100), "omitted in this JSON");
            var enemies = loaded.Enemies;

            var easy = enemies.Get(1, 1, EnemyTier.Easy);
            Assert.That((easy.Id, easy.NameId, easy.Pack, easy.Chapter), Is.EqualTo(("pack-1-order-1-easy", "chapter-1-easy", 1, 1)),
                "id and name key derived from pack, order and tier (ENEMY_DECK_1 4-1)");
            var row = easy.Deck;
            Assert.That(row, Is.Not.Null);
            Assert.That(row.DiceFaces.All(die => die.SequenceEqual(new[] { 0, 1, 3, 3, 4, 4 })), Is.True);
            Assert.That(row.CardIds, Is.EqualTo(new[] { "10000", "10100" }));
            Assert.That(row.Order, Is.EqualTo(EnemyCardOrder.Shuffle));
            Assert.That(row.Chains.Single().From, Is.EqualTo("10000"));
            Assert.That(row.RefillShape, Is.EqualTo(EnemyRefillShape.Cycle));
            Assert.That(row.RefillValues, Is.EqualTo(new[] { 3, 4, 2 }));
            Assert.That(row.PlaysPerTurn, Is.EqualTo(new[] { 1, 2 }));

            var legacy = enemies.Get(1, 1, EnemyTier.Medium);
            Assert.That((legacy.Id, legacy.NameId), Is.EqualTo(("legacy-medium", "chapter-1-medium")), "a written id stays, the empty name key is derived");
            Assert.That(legacy.Deck, Is.Null, "rows without enemyDeck keep attack dice");
            var hard = enemies.Get(1, 1, EnemyTier.Hard);
            Assert.That((hard.Id, hard.NameId), Is.EqualTo(("explicit-hard", "explicit-name")), "written ids win over derived ones");
            Assert.That(enemies.Get(1, 1, EnemyTier.Elite).Id, Is.EqualTo("pack-1-order-1-elite"));
            var boss = enemies.GetBoss(1, 1);
            Assert.That((boss.Id, boss.NameId, boss.BossOf, boss.Pack), Is.EqualTo(("boss-1-order-1", "chapter-1-boss", 1, 1)));
        }

        [Test]
        public void GeneralBattleDifficultyUsesCompletedGeneralBattles()
        {
            var enemies = CombatDataLoader.LoadDefault().Enemies;
            var tiers = Enumerable.Range(0, enemies.GeneralBattlesPerChapter)
                .Select(completed => enemies.GetForGeneralBattle(1, 2, completed).Tier);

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
        public void RewardGrowsByHalfOfTheLeverageWhileEnemyDamageTakesAllOfIt()
        {
            var rules = CombatDataLoader.LoadDefault().Rules;

            Assert.That(new[] { 10, 11, 20, 30 }.Select(rules.RewardFactorThousandths), Is.EqualTo(new[] { 1000, 1050, 1500, 2000 }));
            Assert.That(rules.VictoryReward(40, 40, 40, 10), Is.EqualTo(new BigInteger(40)));
            Assert.That(rules.VictoryReward(40, 40, 40, 30), Is.EqualTo(new BigInteger(80)));
            Assert.That(rules.VictoryReward(40, 40, 41, 30), Is.EqualTo(new BigInteger(90)));
            Assert.That(rules.ScaleEnemyAttack(40, 30), Is.EqualTo(new BigInteger(120)));
            Assert.That(rules.IsValidLeverage(31), Is.False);
        }

        // 보상 증가율을 적지 않은 자료와 생성자 기본값은 옛 규칙(보상도 배율 그대로)이다.
        [Test]
        public void OmittedRewardGrowthKeepsTheFullLeverageReward()
        {
            var full = new CombatRules(30, 10, 50, 1, 5, 2);
            Assert.That(full.LeverageRewardPercent, Is.EqualTo(100));
            Assert.That(full.VictoryReward(12, 4, 5, 11), Is.EqualTo(new BigInteger(19)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CombatRules(30, 10, 50, 1, 5, 2, 101));
        }

        [Test]
        public void LeverageRoundsUpAfterScalingAndOnlyStrictOverkillAddsReward()
        {
            var rules = CombatDataLoader.LoadDefault().Rules;

            Assert.That(rules.ScaleEnemyAttack(3, 11), Is.EqualTo(new BigInteger(4)));
            Assert.That(rules.VictoryReward(12, 4, 4, 11), Is.EqualTo(new BigInteger(13)), "ceil(12 × 1.05)");
            Assert.That(rules.VictoryReward(12, 4, 5, 11), Is.EqualTo(new BigInteger(18)), "ceil(17 × 1.05)");
        }
    }
}
