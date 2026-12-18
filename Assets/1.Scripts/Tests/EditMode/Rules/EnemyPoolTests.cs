using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Progression;
using Game.Core.Shop;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    // N40-LIVE: 새 풀(팩 3 × 진입 순서 3 × 등급 5 = 45행)을 팩·순서·등급으로 찾는 코어(EnemyCatalog·RunProgression)와
    // 「예고 = 실제」 검사(재섞기·연쇄·패스·보스 전환). 손으로 만든 고정 행이라 헤드리스로 돈다. 실제 데이터 45행 검사는 EnemyPoolDataTests(Unity 전용).
    public sealed class EnemyPoolTests
    {
        private static readonly EnemyTier[] GeneralTiers = { EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Hard, EnemyTier.Elite };

        // 팩 3 × 순서 3 × (쉬움·중간·어려움·엘리트) 36행 + 보스 9행. id는 ENEMY_DECK_1 4-1 규칙.
        private static List<EnemyDefinition> PackedRows(bool includeBosses = true)
        {
            var rows = new List<EnemyDefinition>();
            for (int pack = 1; pack <= 3; pack++)
            for (int order = 1; order <= 3; order++)
            {
                foreach (var tier in GeneralTiers)
                    rows.Add(new EnemyDefinition($"pack-{pack}-order-{order}-{tier.ToString().ToLowerInvariant()}", order, tier,
                        3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }, nameId: $"chapter-{order}-{tier.ToString().ToLowerInvariant()}", pack: pack));
                if (includeBosses)
                    rows.Add(new EnemyDefinition($"boss-{pack}-order-{order}", order, EnemyTier.Boss, 3, 1, 1,
                        new[] { 1, 1, 1, 1, 1, 1 }, bossOf: pack, nameId: $"chapter-{pack}-boss"));
            }
            return rows;
        }

        private static readonly EnemyTier[] GeneralOrder =
            { EnemyTier.Easy, EnemyTier.Easy, EnemyTier.Medium, EnemyTier.Medium, EnemyTier.Hard };

        [Test]
        public void ThePackedCatalogHoldsFortyFiveRowsAndEveryPackOrderTierCellIsADifferentRow()
        {
            var catalog = new EnemyCatalog(PackedRows(), GeneralOrder);
            Assert.That(catalog.All.Count, Is.EqualTo(45));

            var found = new List<EnemyDefinition>();
            for (int pack = 1; pack <= 3; pack++)
            for (int order = 1; order <= 3; order++)
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            {
                var row = catalog.Get(pack, order, tier);
                found.Add(row);
                Assert.That((row.Pack, row.Chapter, row.Tier), Is.EqualTo((pack, order, tier)), row.Id);
                Assert.That(row.Id, Is.EqualTo(tier == EnemyTier.Boss
                    ? $"boss-{pack}-order-{order}"
                    : $"pack-{pack}-order-{order}-{tier.ToString().ToLowerInvariant()}"));
                if (tier == EnemyTier.Boss)
                {
                    Assert.That(row.BossOf, Is.EqualTo(pack));
                    Assert.That(row, Is.SameAs(catalog.GetBoss(pack, order)));
                    Assert.That(row.NameId, Is.EqualTo($"chapter-{pack}-boss"), "one name key per boss");
                }
                else
                {
                    Assert.That(row.NameId, Is.EqualTo($"chapter-{order}-{tier.ToString().ToLowerInvariant()}"), "one name key per order and tier across packs");
                }
            }

            Assert.That(found.Distinct().Count(), Is.EqualTo(45), "no two cells share a row");
            Assert.That(catalog.All, Is.EquivalentTo(found));
        }

        [Test]
        public void GeneralBattlesFollowTheSharedOrderInsideThePackAndEntryOrder()
        {
            var catalog = new EnemyCatalog(PackedRows(), GeneralOrder);
            for (int pack = 1; pack <= 3; pack++)
            for (int order = 1; order <= 3; order++)
            {
                var rows = Enumerable.Range(0, catalog.GeneralBattlesPerChapter)
                    .Select(completed => catalog.GetForGeneralBattle(pack, order, completed)).ToArray();
                Assert.That(rows.Select(row => row.Tier), Is.EqualTo(GeneralOrder));
                Assert.That(rows.All(row => row.Pack == pack && row.Chapter == order), Is.True, $"pack {pack} order {order}");
                Assert.That(rows[0], Is.SameAs(rows[1]), "the same row twice in a row");
                Assert.That(catalog.GetElite(pack, order), Is.SameAs(catalog.Get(pack, order, EnemyTier.Elite)));
                Assert.That(catalog.GetEventBattle(pack, order).Tier, Is.EqualTo(EnemyTier.Medium), "T42");
                Assert.That(catalog.GetEventBattle(pack, order), Is.SameAs(catalog.GetForGeneralBattle(pack, order, 2)));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => catalog.GetForGeneralBattle(1, 1, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => catalog.Get(4, 1, EnemyTier.Easy), "no pack 4");
        }

        [Test]
        public void PacklessRowsServeEveryPackAndAPackedCatalogRejectsThePacklessLookup()
        {
            var legacyRows = GeneralTiers.Append(EnemyTier.Boss).Select(tier => new EnemyDefinition(
                $"legacy-{tier}", 2, tier, 5, 1, 1, new[] { 1, 1, 1, 1, 1, 1 })).Concat(new[]
                {
                    new EnemyDefinition("legacy-b-1", 1, EnemyTier.Boss, 5, 1, 1, new[] { 1, 1, 1, 1, 1, 1 })
                }).ToList();
            legacyRows.AddRange(GeneralTiers.Select(tier => new EnemyDefinition(
                $"legacy-1-{tier}", 1, tier, 5, 1, 1, new[] { 1, 1, 1, 1, 1, 1 })));
            var legacy = new EnemyCatalog(legacyRows, GeneralOrder);
            foreach (int pack in new[] { 1, 2, 3 })
                Assert.That(legacy.Get(pack, 2, EnemyTier.Easy), Is.SameAs(legacy.Get(2, EnemyTier.Easy)), "a pack-less row is every pack's row");
            Assert.That(legacy.Get(2, EnemyTier.Easy).Pack, Is.Zero);

            var packed = new EnemyCatalog(PackedRows(), GeneralOrder);
            Assert.Throws<ArgumentOutOfRangeException>(() => packed.Get(1, EnemyTier.Easy), "a packed catalog needs the pack");
            Assert.Throws<ArgumentOutOfRangeException>(() => packed.GetForGeneralBattle(1, 0));
        }

        [Test]
        public void TheCatalogRejectsDuplicateIncompleteAndMismatchedPackRows()
        {
            var duplicate = PackedRows();
            duplicate.Add(new EnemyDefinition("pack-2-order-2-hard-again", 2, EnemyTier.Hard, 3, 1, 1,
                new[] { 1, 1, 1, 1, 1, 1 }, pack: 2));
            Assert.Throws<ArgumentException>(() => new EnemyCatalog(duplicate, GeneralOrder), "same pack/order/tier twice");

            var missing = PackedRows().Where(row => row.Id != "pack-2-order-3-hard").ToList();
            var error = Assert.Throws<ArgumentException>(() => new EnemyCatalog(missing, GeneralOrder));
            Assert.That(error.Message, Does.Contain("Pack 2 order 3").And.Contain("Hard"));

            Assert.Throws<ArgumentException>(() => new EnemyDefinition("boss-1-order-1", 1, EnemyTier.Boss, 3, 1, 1,
                new[] { 1, 1, 1, 1, 1, 1 }, bossOf: 1, pack: 2), "a boss row's pack is its boss number");
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyDefinition("pack--1", 1, EnemyTier.Easy, 3, 1, 1,
                new[] { 1, 1, 1, 1, 1, 1 }, pack: -1));
            Assert.That(new EnemyDefinition("boss-3-order-1", 1, EnemyTier.Boss, 3, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }, bossOf: 3).Pack,
                Is.EqualTo(3), "a boss row's pack is its boss number even when it is not written");
        }

        // 런이 팩 번호(Chapter)와 진입 순서(ChapterOrder)로 일반·엘리트 적을 고른다(보스는 팩 보스 × 순서).
        [Test]
        public void AFreeOrderRunMeetsTheRowsOfItsPackAndEntryOrder()
        {
            var combat = FixtureCombat(PackedRows());
            var run = new RunProgression(combat, FixtureShop(), FixtureDice(), seed: 7);
            var catalog = combat.Enemies;
            var picks = new[] { 3, 1, 2 };

            for (int order = 1; order <= 3; order++)
            {
                int pack = picks[order - 1];
                run.SelectChapter(pack);
                Assert.That((run.Chapter, run.ChapterOrder), Is.EqualTo((pack, order)));
                run.ConfirmNodePreview();

                var generalTiers = new List<EnemyTier>();
                int elites = 0;
                for (int step = 0; step < 400 && !run.IsBossNext; step++)
                {
                    switch (run.Phase)
                    {
                        case RunPhase.NodeSelect:
                            while (run.CanFlipNode)
                                run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
                            if (run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp).Id) == NodeKind.Event)
                                run.CompleteUnconfiguredEvent();
                            break;
                        case RunPhase.BattleReady:
                            var enemy = run.PendingEnemy;
                            Assert.That(enemy, Is.SameAs(catalog.Get(pack, order, enemy.Tier)), $"pack {pack} order {order} {enemy.Tier}");
                            Assert.That(enemy.Pack, Is.EqualTo(pack));
                            if (enemy.Tier == EnemyTier.Elite) elites++;
                            else
                            {
                                Assert.That(enemy, Is.SameAs(catalog.GetForGeneralBattle(pack, order, run.CompletedGeneralBattles)));
                                generalTiers.Add(enemy.Tier);
                            }
                            WinBattle(run);
                            break;
                        case RunPhase.ElitePreview:
                            run.ConfirmNodePreview();
                            break;
                        case RunPhase.Shop:
                            run.LeaveShop();
                            break;
                        default:
                            Assert.Fail($"unexpected phase {run.Phase}");
                            break;
                    }
                }

                Assert.That(generalTiers, Is.EqualTo(GeneralOrder), $"pack {pack} order {order}: five general battles");
                Assert.That(elites, Is.EqualTo(1));
                Assert.That(run.PendingEnemy, Is.SameAs(catalog.GetBoss(pack, order)), "boss = the pack's boss at this entry order");
                WinBattle(run);
                run.ContinueBossReward();
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Cleared));
            Assert.That(run.ClearedChapters, Is.EqualTo(picks));
        }

        [TestCase(2)]
        [TestCase(3)]
        public void TheEventBattleEnemyIsTheMediumRowOfThePack(int pack)
        {
            var combat = FixtureCombat(PackedRows());
            var run = new RunProgression(combat, FixtureShop(), FixtureDice(), seed: 3,
                events: EventFixture.Catalog(Game.Core.Events.EventOptionKind.Battle));
            run.SelectChapter(pack);
            run.ConfirmNodePreview();
            for (int step = 0; step < 100 && run.Phase != RunPhase.Event; step++)
            {
                switch (run.Phase)
                {
                    case RunPhase.NodeSelect:
                        while (run.CanFlipNode)
                            run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
                        var faceUp = run.AvailableNodes.Where(node => node.IsFaceUp).ToArray();
                        run.SelectNode((faceUp.Any(node => node.Kind == NodeKind.Event) ? faceUp.First(node => node.Kind == NodeKind.Event) : faceUp[0]).Id);
                        break;
                    case RunPhase.BattleReady:
                        WinBattle(run);
                        break;
                    case RunPhase.ElitePreview:
                        run.ConfirmNodePreview();
                        break;
                    case RunPhase.Shop:
                        run.LeaveShop();
                        break;
                }
            }

            Assert.That(run.Phase, Is.EqualTo(RunPhase.Event));
            Assert.That(run.TryChooseEventOption(0), Is.True);
            Assert.That(run.Battle.Enemy, Is.SameAs(combat.Enemies.GetEventBattle(pack, run.ChapterOrder)));
            Assert.That(run.Battle.Enemy.Tier, Is.EqualTo(EnemyTier.Medium));
            Assert.That(run.Battle.Enemy.Pack, Is.EqualTo(pack));
        }

        // ---------- 예고 = 실제(재섞기·연쇄·패스·보스 전환) ----------

        // 공격 주사위 칸 diceCount개(1~diceCount번 주사위)짜리 카드.
        private static CardDefinition Hit(string id, int diceCount) =>
            Normal(id, Enumerable.Range(1, diceCount).Select(die => A(die)).ToArray());

        private static readonly CardDefinition[] DeckCards =
            { Hit("x-a", 1), Hit("x-b", 2), Hit("x-c", 3), Hit("x-d", 1), Hit("x-e", 2) };

        private static EnemyDeckSpec Spec(string[] ids, EnemyCardOrder order, EnemyRefillShape shape, int[] counts, int[] plays,
            EnemyChain[] chains = null, int phasePlayBonus = 0, EnemyRefillPattern phaseRefill = null) =>
            new EnemyDeckSpec(Enumerable.Range(0, 4).Select(_ => new[] { 0, 1, 1, 2, 2, 3 }), ids, order, shape, counts, plays,
                chains, phasePlayBonus, phaseRefill);

        private static EnemyDefinition DeckRow(string id, EnemyDeckSpec deck, EnemyTier tier = EnemyTier.Easy) =>
            new EnemyDefinition(id, 1, tier, 40, 3, 1, new[] { 1, 1, 1, 1, 1, 1 }, bossPhase: tier == EnemyTier.Boss ? new BossPhase(50, 2, 2) : null,
                bossOf: tier == EnemyTier.Boss ? 1 : 0, deck: deck);

        private static Dictionary<string, EnemyDefinition> ForecastRows()
        {
            var rows = new Dictionary<string, EnemyDefinition>();
            var ids3 = new[] { "x-a", "x-b", "x-c" };
            var ids4 = new[] { "x-a", "x-b", "x-c", "x-d" };
            var ids5 = new[] { "x-a", "x-b", "x-c", "x-d", "x-e" };
            rows.Add("shuffle-fixed", DeckRow("shuffle-fixed", Spec(ids4, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 3 }, new[] { 1 })));
            rows.Add("shuffle-cycle", DeckRow("shuffle-cycle", Spec(ids4, EnemyCardOrder.Shuffle, EnemyRefillShape.Cycle, new[] { 3, 4, 2 }, new[] { 1, 2 })));
            rows.Add("deck-order", DeckRow("deck-order", Spec(ids3, EnemyCardOrder.DeckOrder, EnemyRefillShape.Fixed, new[] { 2 }, new[] { 1, 2 })));
            rows.Add("deck-order-unaligned", DeckRow("deck-order-unaligned", Spec(ids4, EnemyCardOrder.DeckOrder, EnemyRefillShape.Fixed, new[] { 2 }, new[] { 1, 2 })));
            rows.Add("chain", DeckRow("chain", Spec(ids3, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 2 }, new[] { 2, 1 },
                new[] { new EnemyChain("x-c", "x-a") })));
            rows.Add("decrease", DeckRow("decrease", Spec(ids5, EnemyCardOrder.Shuffle, EnemyRefillShape.Decrease, new[] { 3, 1 }, new[] { 1 })));
            rows.Add("boss-play-bonus", DeckRow("boss-play-bonus", Spec(ids5, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 2 }, new[] { 2 },
                new[] { new EnemyChain("x-b", "x-e") }, phasePlayBonus: 1), EnemyTier.Boss));
            rows.Add("boss-phase-refill", DeckRow("boss-phase-refill", Spec(ids3, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 2 }, new[] { 1 },
                phaseRefill: EnemyRefillPattern.Fixed(1)), EnemyTier.Boss));

            return rows;
        }

        [TestCase("shuffle-fixed")]
        [TestCase("shuffle-cycle")]
        [TestCase("deck-order")]
        [TestCase("deck-order-unaligned")]
        [TestCase("chain")]
        [TestCase("decrease")]
        [TestCase("boss-play-bonus")]
        [TestCase("boss-phase-refill")]
        public void EveryTurnPlaysExactlyTheCardsForecastBeforeIt(string rowName)
        {
            var data = BattleKit.Combat(DeckCards);
            var row = ForecastRows()[rowName];
            foreach (int seed in new[] { 1, 2, 3 })
            {
                bool drift = EnemyForecastCheck.Run(data, row, seed);
                if (rowName == "deck-order")
                    Assert.That(drift, Is.False, "a deck whose size fits the plays replays the table order");
            }
        }

        // ---------- 런 고정 데이터 ----------

        private static CombatData FixtureCombat(IEnumerable<EnemyDefinition> rows) =>
            new CombatData(new CombatRules(1000, 10, 50, 1, 5, 2), new EnemyCatalog(rows, GeneralOrder),
                new[] { C10000(), C10100() }, new BattleSetup(new[] { "10000", "10000", "10000", "10000", "10000" }, 4));

        private static ShopSettings FixtureShop() => new ShopSettings(6, 5, 1, 3, 1, 1,
            new[] { new ShopProduct(52, ShopTier.Medium) }, new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 },
            Enumerable.Repeat<IReadOnlyList<int>>(new[] { 60, 30, 10 }, 3), // 챕터 3개 × 상점 6번 = 18번
            new ShopCardSettings(3, 6, 10, new[] { new ShopCardProduct(Normal("20000", A(1), A(2)), ShopCardTier.Normal) }));

        private static SixSidedDie[] FixtureDice() =>
            Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();

        private static void WinBattle(RunProgression run)
        {
            run.StartBattle(10);
            for (int cards = 0; cards < 20 && run.Battle.Status == BattleStatus.Ongoing; cards++)
                run.PlayCard(0);
            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            run.CompleteBattle();
        }
    }

    // 이벤트 데이터 고정 값(선택지 하나짜리 이벤트 3개). 이벤트 전투 선택지를 0번으로 고를 수 있다.
    internal static class EventFixture
    {
        public static Game.Core.Events.EventCatalog Catalog(Game.Core.Events.EventOptionKind kind)
        {
            var option = new Game.Core.Events.EventOption(kind, new[] { Game.Core.Events.EventGoalKind.CardsLoose },
                Game.Core.Events.EventRewardKind.Card);
            return new Game.Core.Events.EventCatalog(
                Enumerable.Range(1, 3).Select(index => new Game.Core.Events.EventDefinition($"fixture-{index}", new[] { option })),
                Enumerable.Range(1, 3).Select(row => new Game.Core.Events.EventChapterBalance(row, 2, 1, 6, 0, 10, 20, 12)), 3, 10, 3);
        }
    }

    /// <summary>
    /// 예고 = 실제 검사(N40-LIVE): 적 덱 행 하나를 고정 시드로 여러 턴 돌려, 매 적 턴 직전의 EnemyForecast(카드 순서)와 그 턴 EnemyTurn.Plays의
    /// 카드 순서가 같은지 본다. 플레이어는 방어 카드만 내서 적은 이기지도 지지도 않고 계속 행동한다. 홀수 턴은 패스, 짝수 턴은 카드를 내서
    /// 카운트를 채우며, 보스 전환 효과가 있는 행은 3번째 적 턴 전에 전환을 건다. 실패 메시지는 행 id로 시작한다.
    /// </summary>
    internal static class EnemyForecastCheck
    {
        public const int Turns = 12;

        /// <summary>검사를 돌린다. 덱 순서(연쇄 없음) 행의 스트림이 표 순서에서 벗어나면 true(예고 = 실제 검사와는 별개의 관찰, 아래 설명).</summary>
        public static bool Run(CombatData data, EnemyDefinition row, int seed, Func<string, CardDefinition> enemyCards = null)
        {
            string where = $"[{row.Id} seed {seed}] ";
            var guard = data.GetCard("10100");
            var battle = BattleKit.Start(data, row, BattleKit.FlatDice(1), new Random(seed), 10,
                startingHealth: BigInteger.Pow(10, 12), deck: Enumerable.Repeat(guard, 6).ToArray(), enemyCards: enemyCards);
            var deck = battle.EnemyDeck;
            Assert.That(deck, Is.Not.Null, where + "is a deck row");
            var spec = row.Deck;
            bool hasPhaseEffect = spec.PhasePlayBonus > 0 || spec.PhaseRefill != null;
            bool phaseSeenByLastPlan = false; // 지금 예고를 정한 시점(지난 적 턴 끝)에 보스 전환이 이미 걸려 있었는가
            var stream = new List<string>();

            for (int turn = 0; turn < Turns; turn++)
            {
                var forecast = Ids(battle.EnemyForecast);
                int expected = Math.Min(spec.PlaysPerTurn[turn % spec.PlaysPerTurn.Count] + (phaseSeenByLastPlan ? spec.PhasePlayBonus : 0),
                    EnemyPlayPattern.MaxCardsPerTurn + spec.PhasePlayBonus);
                Assert.That(forecast.Length, Is.EqualTo(expected), where + $"turn {turn}: forecast size");
                Assert.That(forecast, Is.Not.Empty, where + $"turn {turn}: a deck row always forecasts");
                Assert.That(deck.DrawCount + deck.DiscardCount + forecast.Length, Is.EqualTo(spec.CardIds.Count),
                    where + $"turn {turn}: draw + discard + forecast = the whole deck (no card lost or doubled by a reshuffle)");

                if (turn == 2 && hasPhaseEffect)
                {
                    Assert.That(deck.ApplyPhase(), Is.True, where + "phase applies once");
                    Assert.That(Ids(battle.EnemyForecast), Is.EqualTo(forecast), where + "the phase leaves the forecast already decided alone");
                }

                BattleActionResult result;
                if (turn % 2 == 0)
                {
                    result = battle.Pass();
                }
                else
                {
                    result = null;
                    for (int submitted = 0; result == null || !result.EnemyAttacked; submitted++)
                    {
                        Assert.That(submitted, Is.LessThan(8), where + $"turn {turn}: the count runs out");
                        Assert.That(deck.RemainingCount, Is.GreaterThan(0), where + "count before submit");
                        result = battle.PlayCard(0);
                    }
                }

                Assert.That(battle.Status, Is.EqualTo(BattleStatus.Ongoing), where + $"turn {turn}");
                Assert.That(result.EnemyTurn, Is.Not.Null, where + $"turn {turn}: the enemy acted");
                var played = Ids(result.EnemyTurn.Plays.Select(play => play.Card));
                Assert.That(played, Is.EqualTo(forecast), where + $"turn {turn}: forecast == played");
                Assert.That(Ids(result.EnemyTurn.NextForecast), Is.EqualTo(Ids(battle.EnemyForecast)), where + $"turn {turn}: NextForecast == EnemyForecast");
                Assert.That(result.EnemyTurn.RefilledCount, Is.EqualTo(deck.RemainingCount), where + $"turn {turn}: refilled count");
                Assert.That(battle.RemainingEnemyCount, Is.EqualTo(deck.RemainingCount), where + $"turn {turn}: shown count");
                stream.AddRange(played);
                phaseSeenByLastPlan = deck.IsPhaseApplied;
            }

            // 연쇄 없는 섞음 행은 덱의 모든 카드가 나온다. (재섞기는 낸 카드만 다시 섞고 이미 정한 예고 카드는 빠지므로 섞음 행의 한 바퀴가
            // 장수 n칸에 딱 맞지는 않는다 — 카드 수 보존은 위 턴별 검사가 본다.)
            var ids = spec.CardIds;
            Assert.That(stream.Count, Is.GreaterThan(ids.Count), where + "played through at least one reshuffle");
            if (spec.Chains.Count == 0 && spec.Order == EnemyCardOrder.Shuffle)
                Assert.That(stream.Distinct(), Is.EquivalentTo(ids.Distinct()), where + "every card of the deck comes up after the reshuffles");

            // 관찰(실패 아님): 덱 순서 행이 표 순서를 계속 도는가. 한 턴의 예고가 덱 한 바퀴의 경계를 가로지르면(예: 4장 덱에 장수 [1,2])
            // 낸 카드만 다시 쌓는 재섞기 때문에 다음 바퀴가 어긋난다. 예고 = 실제와는 별개라 여기서는 결과만 돌려주고 호출하는 쪽이 보고한다.
            if (spec.Chains.Count == 0 && spec.Order == EnemyCardOrder.DeckOrder)
                return Enumerable.Range(0, stream.Count).Any(index => stream[index] != ids[index % ids.Count]);
            return false;
        }

        private static string[] Ids(IEnumerable<CardDefinition> cards) => cards.Select(card => card.Id).ToArray();
    }
}
