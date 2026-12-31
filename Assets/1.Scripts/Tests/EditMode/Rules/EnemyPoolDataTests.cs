using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// N40-LIVE 새 풀 실제 데이터 검사(Resources → Unity EditMode 전용): 45행 로드, (팩 × 순서 × 등급) 45칸이 모두 다른 행, 행 id·이름 키,
    /// 이벤트 전투 중간 행, 보스 전환 효과, 그리고 45행 각각의 「예고 = 실제」. 코드 쪽 검사는 헤드리스 EnemyPoolTests가 맡는다.
    /// 데이터(CombatBalance.json)에 새 풀 행이 아직 없으면(옛 12+9행) 무시된다 — D 단계(45행 투입) 뒤에 실제로 돈다.
    /// </summary>
    public sealed class EnemyPoolDataTests
    {
        private static CombatData LivePool()
        {
            var data = CombatDataLoader.LoadDefault();
            if (!data.Enemies.All.Any(enemy => enemy.Pack != 0 && enemy.Tier != EnemyTier.Boss))
                Assert.Ignore("CombatBalance.json has no pack rows yet (N40-LIVE step D: 45 enemyDeck rows).");
            return data;
        }

        [Test]
        public void TheLivePoolHasFortyFiveDeckRowsOneForEveryPackOrderAndTier()
        {
            var data = LivePool();
            var enemies = data.Enemies;
            Assert.That(enemies.All.Count, Is.EqualTo(45), "3 packs x 3 entry orders x (4 general/elite tiers + boss)");

            var cells = new List<EnemyDefinition>();
            for (int pack = 1; pack <= 3; pack++)
            for (int order = 1; order <= 3; order++)
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            {
                var row = enemies.Get(pack, order, tier);
                cells.Add(row);
                string tierName = tier.ToString().ToLowerInvariant();
                Assert.That((row.Pack, row.Chapter, row.Tier), Is.EqualTo((pack, order, tier)), row.Id);
                Assert.That(row.Id, Is.EqualTo(tier == EnemyTier.Boss ? $"boss-{pack}-order-{order}" : $"pack-{pack}-order-{order}-{tierName}"));
                Assert.That(row.NameId, Is.EqualTo(tier == EnemyTier.Boss ? $"chapter-{pack}-boss" : $"chapter-{order}-{tierName}"), row.Id);
                Assert.That(row.Deck, Is.Not.Null, row.Id + " is a deck row");
                Assert.That(row.Manpower, Is.GreaterThan(0), row.Id);
                if (tier == EnemyTier.Boss)
                    Assert.That(row.BossOf, Is.EqualTo(pack), row.Id);
            }

            Assert.That(cells.Distinct().Count(), Is.EqualTo(45), "no two cells share a row");
            Assert.That(enemies.All, Is.EquivalentTo(cells));
            Assert.That(enemies.All.Select(row => row.Id).Distinct().Count(), Is.EqualTo(45));
            Assert.That(enemies.All.Select(row => row.NameId).Distinct().Count(), Is.EqualTo(15),
                "12 name keys shared across the packs (order x tier) + 3 boss names");
        }

        [Test]
        public void GeneralBattleEliteAndEventBattleRowsComeFromThePackAndEntryOrder()
        {
            var enemies = LivePool().Enemies;
            var order = new[] { EnemyTier.Easy, EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Medium, EnemyTier.Hard };
            for (int pack = 1; pack <= 3; pack++)
            for (int entry = 1; entry <= 3; entry++)
            {
                Assert.That(Enumerable.Range(0, enemies.GeneralBattlesPerChapter)
                    .Select(completed => enemies.GetForGeneralBattle(pack, entry, completed)).Select(row => (row.Pack, row.Chapter, row.Tier)),
                    Is.EqualTo(order.Select(tier => (pack, entry, tier))));
                Assert.That(enemies.GetElite(pack, entry).Tier, Is.EqualTo(EnemyTier.Elite));
                Assert.That(enemies.GetEventBattle(pack, entry), Is.SameAs(enemies.Get(pack, entry, EnemyTier.Medium)), "T42");
                Assert.That(enemies.GetBoss(pack, entry).BossOf, Is.EqualTo(pack));
            }
        }

        // T145: 행동 간격과 한 턴 장수를 한 값으로 고정하지 않는다. 모든 행이 1장 간격을 포함한 1~3장 간격을 섞고, 한 턴 장수도 두 가지 이상이며, 카드 종류가 3가지 이상이다.
        [Test]
        public void EveryLiveRowVariesItsIntervalTurnSizeAndCards()
        {
            foreach (var row in LivePool().Enemies.All)
            {
                var intervals = Enumerable.Range(0, 6).Select(row.Deck.Refill.ValueAt).Distinct().ToArray();
                Assert.That(intervals.Length, Is.GreaterThanOrEqualTo(2), row.Id + " interval");
                Assert.That(intervals, Does.Contain(1), row.Id + " interval");
                Assert.That(intervals, Is.All.InRange(1, 3), row.Id + " interval");
                Assert.That(row.Deck.PlaysPerTurn.Distinct().Count(), Is.GreaterThanOrEqualTo(2), row.Id + " cards per turn");
                Assert.That(row.Deck.CardIds.Distinct().Count(), Is.GreaterThanOrEqualTo(3), row.Id + " card kinds");
            }
        }

        // ENEMY_DECK_1 1절·4-1: 팩 1 보스는 전환 효과 없음, 팩 2는 연속 제출 +1, 팩 3은 리필을 고정 1로. 전환 조건은 인력 50 %.
        [TestCase(1, 0, false)]
        [TestCase(2, 1, false)]
        [TestCase(3, 0, true)]
        public void BossTransitionEffectsAreTheRowConstantsOfTheirPack(int pack, int playBonus, bool refillFixedOne)
        {
            var enemies = LivePool().Enemies;
            for (int order = 1; order <= 3; order++)
            {
                var boss = enemies.GetBoss(pack, order);
                Assert.That(boss.Deck.PhasePlayBonus, Is.EqualTo(playBonus), boss.Id);
                Assert.That(boss.Deck.PhaseRefill != null, Is.EqualTo(refillFixedOne), boss.Id);
                if (refillFixedOne)
                {
                    Assert.That(boss.Deck.PhaseRefill.Shape, Is.EqualTo(EnemyRefillShape.Fixed), boss.Id);
                    Assert.That(boss.Deck.PhaseRefill.Values.SequenceEqual(new[] { 1 }), Is.True, boss.Id + " refill is fixed 1 after the transition");
                }
                if (pack != 1)
                    Assert.That(boss.BossPhase?.HealthThresholdPercent, Is.EqualTo(50), boss.Id + " transitions at half its manpower");
            }
        }

        // 예고 = 실제: 45행 각각을 고정 시드 3개로 12적 턴(패스·카드 번갈아, 전환 효과 행은 3번째 턴 전에 전환) 돌려 매 턴 예고 카드 순서와 낸 카드 순서가 같은지 본다.
        [Test]
        public void EveryLiveRowPlaysExactlyTheCardsItForecast()
        {
            var data = LivePool();
            var failures = new List<string>();
            foreach (var row in data.Enemies.All.Where(enemy => enemy.Deck != null))
            foreach (int seed in new[] { 11, 12, 13 })
            {
                try
                {
                    EnemyForecastCheck.Run(data, row, seed); // 연쇄 없는 덱 순서 행은 표 순서 반복도 단언한다(T131)
                }
                catch (Exception exception)
                {
                    failures.Add($"{row.Id} (seed {seed}): {exception.Message.Split('\n')[0]}");
                }
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
