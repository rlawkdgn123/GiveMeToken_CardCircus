using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    // N40·T91·T92 적 덱 코어(ENEMY_DECK_1 1·2절): 리필·장수 패턴, 섞음·덱 순서·연쇄, 예고 = 실제, 누적 처리, 보스 전환.
    public sealed class EnemyDeckTests
    {
        private static readonly CardDefinition HitOne = Card("hit-1", 1);
        private static readonly CardDefinition HitTwo = Card("hit-2", 2);
        private static readonly CardDefinition HitThree = Card("hit-3", 3);
        private static readonly CardDefinition HitFour = Card("hit-4", 4);

        [Test]
        public void RefillPatternsGiveTheStartCountAndEachRefillAsRowConstants()
        {
            var fixedK = EnemyRefillPattern.Fixed(3);
            var cycle = EnemyRefillPattern.Cycle(2, 3, 1);
            var decrease = EnemyRefillPattern.Decrease(3, 1);

            Assert.That(Enumerable.Range(0, 5).Select(fixedK.ValueAt), Is.EqualTo(new[] { 3, 3, 3, 3, 3 }));
            Assert.That(Enumerable.Range(0, 5).Select(cycle.ValueAt), Is.EqualTo(new[] { 2, 3, 1, 2, 3 }));
            Assert.That(Enumerable.Range(0, 5).Select(decrease.ValueAt), Is.EqualTo(new[] { 3, 2, 1, 1, 1 }));
            Assert.Throws<ArgumentException>(() => EnemyRefillPattern.Decrease(1, 2));
            Assert.Throws<ArgumentException>(() => EnemyRefillPattern.Cycle(2, 0));
            Assert.Throws<ArgumentException>(() => new EnemyPlayPattern(1, 4));
        }

        [Test]
        public void DeckOrderPlaysTheTableOrderAndTheForecastIsWhatIsPlayed()
        {
            var deck = Deck(new[] { HitOne, HitTwo, HitThree }, EnemyCardOrder.DeckOrder, EnemyRefillPattern.Fixed(2),
                new EnemyPlayPattern(1, 2));
            var state = new EnemyDeckState(deck, new Random(1));

            Assert.That(state.RemainingCount, Is.EqualTo(2));
            Assert.That(Ids(state.Forecast), Is.EqualTo(new[] { "hit-1" }));
            var played = new System.Collections.Generic.List<string>();
            for (int turn = 0; turn < 4; turn++)
            {
                var forecast = Ids(state.Forecast);
                Assert.That(state.CountDown(), Is.False);
                Assert.That(state.CountDown(), Is.True);
                var result = state.TakeTurn();
                Assert.That(Ids(result.Plays.Select(play => play.Card)), Is.EqualTo(forecast), "forecast = actual");
                Assert.That(result.Plays.Count, Is.EqualTo(turn % 2 == 0 ? 1 : 2), "play pattern [1,2]");
                Assert.That(result.RefilledCount, Is.EqualTo(2));
                played.AddRange(Ids(result.Plays.Select(play => play.Card)));
            }

            Assert.That(played, Is.EqualTo(new[] { "hit-1", "hit-2", "hit-3", "hit-1", "hit-2", "hit-3" }),
                "deck order wraps in the same order");
        }

        [Test]
        public void ShuffledDeckIsSeededAndPlaysEveryCardOncePerCycle()
        {
            var cards = new[] { HitOne, HitTwo, HitThree, HitFour };
            var deck = Deck(cards, EnemyCardOrder.Shuffle, EnemyRefillPattern.Fixed(1), new EnemyPlayPattern(2));

            string[] Run(int seed)
            {
                var state = new EnemyDeckState(deck, new Random(seed));
                return Enumerable.Range(0, 4).SelectMany(_ => Ids(state.TakeTurn().Plays.Select(play => play.Card))).ToArray();
            }

            var first = Run(7);
            Assert.That(Run(7), Is.EqualTo(first), "same seed, same plays");
            Assert.That(first.Take(4), Is.EquivalentTo(cards.Select(card => card.Id)));
            Assert.That(first.Skip(4), Is.EquivalentTo(cards.Select(card => card.Id)));
        }

        [Test]
        public void ChainPullsTheTargetNextFromTheDrawPileOrElseTheDiscardPile()
        {
            // 덱 순서 hit-1, hit-2, hit-3, hit-4 · 연쇄 hit-1 → hit-4 · 턴마다 1장.
            var deck = Deck(new[] { HitOne, HitTwo, HitThree, HitFour }, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Fixed(1), new EnemyPlayPattern(1), new[] { new EnemyChain("hit-1", "hit-4") });
            var state = new EnemyDeckState(deck, new Random(1));
            var played = Enumerable.Range(0, 8).Select(_ => state.TakeTurn().Plays.Single().Card.Id).ToArray();

            // 1 → 4(연쇄, 뽑을 더미에서) → 2 → 3 → (표 순서로 다시) 1 → 4 → 2 → 3
            Assert.That(played, Is.EqualTo(new[] { "hit-1", "hit-4", "hit-2", "hit-3", "hit-1", "hit-4", "hit-2", "hit-3" }));
        }

        [Test]
        public void EachCardRollsOnlyItsDiceAndTheTurnSumsEveryHit()
        {
            var faces = new[] { new[] { 2, 2, 2, 2, 2, 2 }, new[] { 3, 3, 3, 3, 3, 3 }, new[] { 5, 5, 5, 5, 5, 5 }, new[] { 7, 7, 7, 7, 7, 7 } };
            var deck = new EnemyDeckDefinition(new[] { HitTwo, HitThree }, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(2), faces);
            var result = new EnemyDeckState(deck, new Random(3)).TakeTurn();

            Assert.That(result.Plays[0].Rolls, Is.EqualTo(new BigInteger[] { 2, 3 }), "two-dice card rolls dice 1-2 only");
            Assert.That(result.Plays[1].Rolls, Is.EqualTo(new BigInteger[] { 2, 3, 5 }));
            Assert.That(result.Plays[0].HitTotal, Is.EqualTo(new BigInteger(5)));
            Assert.That(result.Plays[1].HitTotal, Is.EqualTo(new BigInteger(10)));
            Assert.That(result.HitTotal, Is.EqualTo(new BigInteger(15)), "S is summed once per turn (damage = ceil(S x L) by the caller)");
            Assert.That(result.Plays[1].Hits.Select(hit => hit.DieNumber), Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void PassTriggersTheTurnAtOnce()
        {
            var state = new EnemyDeckState(Deck(new[] { HitOne, HitTwo }, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Fixed(3), new EnemyPlayPattern(1)), new Random(1));
            Assert.That(state.RemainingCount, Is.EqualTo(3));
            state.Pass();
            Assert.That(state.RemainingCount, Is.Zero);
            Assert.That(state.TakeTurn().RefilledCount, Is.EqualTo(3));
        }

        [Test]
        public void PhasePlayBonusStartsWithTheNextForecastAndPhaseRefillClampsAtOnce()
        {
            var bonus = new EnemyDeckState(Deck(new[] { HitOne, HitTwo, HitThree }, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(2), phasePlayBonus: 1), new Random(1));
            Assert.That(bonus.Forecast.Count, Is.EqualTo(2));
            Assert.That(bonus.ApplyPhase(), Is.True);
            Assert.That(bonus.ApplyPhase(), Is.False, "once");
            Assert.That(bonus.Forecast.Count, Is.EqualTo(2), "the forecast already decided stays");
            Assert.That(bonus.TakeTurn().Plays.Count, Is.EqualTo(2));
            Assert.That(bonus.Forecast.Count, Is.EqualTo(3), "+1 from the next forecast");

            var refill = new EnemyDeckState(Deck(new[] { HitOne, HitTwo }, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(1), phaseRefill: EnemyRefillPattern.Fixed(1)), new Random(1));
            Assert.That(refill.RemainingCount, Is.EqualTo(2));
            refill.ApplyPhase();
            Assert.That(refill.RemainingCount, Is.EqualTo(1), "remaining count clamps to the new K");
            Assert.That(refill.TakeTurn().RefilledCount, Is.EqualTo(1));
            Assert.That(refill.TakeTurn().RefilledCount, Is.EqualTo(1));
        }

        // 화면 「행동까지 {0}장 · 다음 {1}」의 {1}: TakeTurn이 채우는 값을 미리 보여 준다. 고정이면 「다음」 생략.
        [Test]
        public void NextRefillCountIsWhatTheNextTurnRefillsAndFixedRefillIsFlagged()
        {
            var cards = new[] { HitOne, HitTwo };

            var cycle = new EnemyDeckState(Deck(cards, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Cycle(3, 2, 1), new EnemyPlayPattern(1)), new Random(1));
            Assert.That(cycle.IsRefillFixed, Is.False);
            Assert.That(cycle.RemainingCount, Is.EqualTo(3));
            var cycleSeen = new List<int>();
            for (int turn = 0; turn < 6; turn++)
            {
                int next = cycle.NextRefillCount;
                Assert.That(cycle.TakeTurn().RefilledCount, Is.EqualTo(next), $"cycle turn {turn}");
                cycleSeen.Add(next);
            }
            Assert.That(cycleSeen, Is.EqualTo(new[] { 2, 1, 3, 2, 1, 3 }));

            var decrease = new EnemyDeckState(Deck(cards, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Decrease(4, 2), new EnemyPlayPattern(1)), new Random(1));
            Assert.That(decrease.IsRefillFixed, Is.False);
            var decreaseSeen = new List<int>();
            for (int turn = 0; turn < 4; turn++)
            {
                int next = decrease.NextRefillCount;
                Assert.That(decrease.TakeTurn().RefilledCount, Is.EqualTo(next), $"decrease turn {turn}");
                decreaseSeen.Add(next);
            }
            Assert.That(decreaseSeen, Is.EqualTo(new[] { 3, 2, 2, 2 }), "stops at the minimum");

            var fixedRefill = new EnemyDeckState(Deck(cards, EnemyCardOrder.DeckOrder,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(1)), new Random(1));
            Assert.That(fixedRefill.IsRefillFixed, Is.True);
            Assert.That(fixedRefill.NextRefillCount, Is.EqualTo(2));
            Assert.That(fixedRefill.TakeTurn().RefilledCount, Is.EqualTo(2));

            // 보스 전환: 한참 돈 뒤에 걸려도 그 순간부터 새 패턴(고정 1)이 쓰이고 「다음」이 사라진다.
            var phase = new EnemyDeckState(Deck(cards, EnemyCardOrder.DeckOrder, EnemyRefillPattern.Cycle(3, 2, 1),
                new EnemyPlayPattern(1), phaseRefill: EnemyRefillPattern.Fixed(1)), new Random(1));
            phase.TakeTurn();
            phase.TakeTurn();
            Assert.That(phase.IsRefillFixed, Is.False);
            Assert.That(phase.NextRefillCount, Is.EqualTo(3), "cycle position 3 before the phase");
            phase.ApplyPhase();
            Assert.That(phase.IsRefillFixed, Is.True);
            Assert.That(phase.NextRefillCount, Is.EqualTo(1));
            for (int turn = 0; turn < 3; turn++)
            {
                int next = phase.NextRefillCount;
                Assert.That(phase.TakeTurn().RefilledCount, Is.EqualTo(next), $"after phase turn {turn}");
                Assert.That(next, Is.EqualTo(1));
            }

            // 전환 리필이 순환이어도 전환 뒤 첫 채우기는 그 패턴의 두 번째 값부터.
            var phaseCycle = new EnemyDeckState(Deck(cards, EnemyCardOrder.DeckOrder, EnemyRefillPattern.Fixed(2),
                new EnemyPlayPattern(1), phaseRefill: EnemyRefillPattern.Cycle(3, 1)), new Random(1));
            phaseCycle.TakeTurn();
            phaseCycle.ApplyPhase();
            Assert.That(phaseCycle.IsRefillFixed, Is.False);
            int phaseNext = phaseCycle.NextRefillCount;
            Assert.That(phaseCycle.TakeTurn().RefilledCount, Is.EqualTo(phaseNext));
            Assert.That(phaseNext, Is.EqualTo(1));
        }

        [Test]
        public void DefinitionRejectsInvalidRows()
        {
            var faces = Flat(1);
            Assert.Throws<ArgumentException>(() => new EnemyDeckDefinition(new[] { HitOne }, EnemyCardOrder.Shuffle,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(2), faces), "deck smaller than one turn");
            Assert.Throws<ArgumentException>(() => new EnemyDeckDefinition(new[] { HitOne, HitTwo }, EnemyCardOrder.Shuffle,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(1), faces, new[] { new EnemyChain("hit-1", "missing") }));
            Assert.Throws<ArgumentException>(() => new EnemyDeckDefinition(new[] { HitOne, HitTwo }, EnemyCardOrder.Shuffle,
                EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(1), faces.Take(3)));
            Assert.Throws<ArgumentException>(() => new EnemyDeckDefinition(new[] { new CardDefinition("empty", 1) },
                EnemyCardOrder.Shuffle, EnemyRefillPattern.Fixed(2), new EnemyPlayPattern(1), faces));
        }

        [Test]
        public void SpecKeepsTheFiveAxesAsIndependentRowConstantsAndBuildsWithTheCardCatalog()
        {
            var faces = new[] { new[] { 1, 1, 1, 2, 2, 2 }, new[] { 0, 2, 4, 4, 4, 4 }, new[] { 1, 1, 1, 2, 2, 2 }, new[] { 0, 2, 4, 4, 4, 4 } };
            var spec = new EnemyDeckSpec(faces, new[] { "hit-1", "hit-2", "hit-2", "hit-4" }, EnemyCardOrder.Shuffle,
                EnemyRefillShape.Cycle, new[] { 2, 3, 1 }, new[] { 1, 2 }, new[] { new EnemyChain("hit-1", "hit-4") },
                phasePlayBonus: 1);

            Assert.That(spec.DiceFaces[1], Is.EqualTo(faces[1]), "axis 1");
            Assert.That(spec.CardIds, Is.EqualTo(new[] { "hit-1", "hit-2", "hit-2", "hit-4" }), "axis 2");
            Assert.That((spec.RefillShape, spec.Order, spec.Chains.Single().To), Is.EqualTo((EnemyRefillShape.Cycle, EnemyCardOrder.Shuffle, "hit-4")), "axis 3");
            Assert.That(spec.RefillValues, Is.EqualTo(new[] { 2, 3, 1 }), "axis 4");
            Assert.That(spec.PlaysPerTurn, Is.EqualTo(new[] { 1, 2 }), "axis 5");

            var catalog = new[] { HitOne, HitTwo, HitThree, HitFour }.ToDictionary(card => card.Id);
            var built = spec.Build(id => catalog.TryGetValue(id, out var card) ? card : null);
            Assert.That(built.Cards.Select(card => card.Id), Is.EqualTo(spec.CardIds));
            Assert.That(built.Cards[1], Is.SameAs(built.Cards[2]), "same card listed twice");
            Assert.That(built.Refill.ValueAt(2), Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => spec.Build(_ => null), "unknown card id");
            Assert.Throws<ArgumentException>(() => new EnemyDeckSpec(faces, new[] { "hit-1" }, EnemyCardOrder.Shuffle,
                EnemyRefillShape.Fixed, new[] { 2 }, new[] { 2 }), "deck smaller than a turn");
            Assert.Throws<ArgumentException>(() => new EnemyDeckSpec(faces, new[] { "hit-1", "hit-2" }, EnemyCardOrder.Shuffle,
                EnemyRefillShape.Decrease, new[] { 1, 3 }, new[] { 1 }), "decrease needs minimum <= start");
        }

        [Test]
        public void AxisSummaryWritesEachAxisForDeckRowsAndLegacyDiceRows()
        {
            var faces = new[] { new[] { 1, 1, 1, 2, 2, 2 }, new[] { 0, 2, 4, 4, 4, 4 }, new[] { 1, 1, 1, 2, 2, 2 }, new[] { 0, 2, 4, 4, 4, 4 } };
            var spec = new EnemyDeckSpec(faces, new[] { "hit-1", "hit-2", "hit-4" }, EnemyCardOrder.Shuffle,
                EnemyRefillShape.Decrease, new[] { 3, 1 }, new[] { 2 }, new[] { new EnemyChain("hit-1", "hit-4") },
                phaseRefill: EnemyRefillPattern.Fixed(1));
            var deckEnemy = new EnemyDefinition("deck-row", 2, EnemyTier.Boss, 60, 2, 2, new[] { 1, 1, 1, 1, 1, 1 },
                bossOf: 3, deck: spec);
            var deckAxes = EnemyAxisSummary.Describe(deckEnemy);
            Assert.That(deckAxes.Dice, Is.EqualTo("1·3번 [1,1,1,2,2,2] · 2·4번 [0,2,4,4,4,4]"));
            Assert.That(deckAxes.Cards, Is.EqualTo("hit-1 hit-2 hit-4"));
            Assert.That(deckAxes.Pattern, Is.EqualTo("리필 감소 · 섞음 · 연쇄 hit-1 → hit-4 · 장수 고정"));
            Assert.That(deckAxes.Count, Is.EqualTo("감소 3 → 1 (전환 뒤 고정 1)"));
            Assert.That(deckAxes.Plays, Is.EqualTo("2"));

            var legacy = new EnemyDefinition("dice-row", 2, EnemyTier.Boss, 72, 2, 2, new[] { 3, 4, 5, 5, 6, 6 },
                bossPhase: new BossPhase(50, 2, 3));
            var legacyAxes = EnemyAxisSummary.Describe(legacy);
            Assert.That(legacyAxes.Dice, Is.EqualTo("공격 2개 [3,4,5,5,6,6] (전환 뒤 3개)"));
            Assert.That(legacyAxes.Cards, Is.EqualTo("— (공격 주사위)"));
            Assert.That(legacyAxes.Count, Is.EqualTo("고정 2"));
            Assert.That(legacyAxes.Plays, Is.EqualTo("—"));
        }

        // N40 전투 연결: 덱 행 적은 예고된 카드로 행동하고, 받는 피해 = ceil(턴 타격 합 S × L)(카드마다 올림 없음).
        [TestCase(10)]
        [TestCase(15)]
        public void DeckEnemyActsWithItsForecastAndTakesCeilOfTheTurnSumTimesLeverage(int leverage)
        {
            var spec = new EnemyDeckSpec(Flat(3), new[] { "hit-2", "hit-1" }, EnemyCardOrder.DeckOrder,
                EnemyRefillShape.Cycle, new[] { 1, 2 }, new[] { 2 });
            var catalog = new[] { HitOne, HitTwo }.ToDictionary(card => card.Id);
            var balance = Balance(spec);
            var battle = BattleState.Start(balance, balance.Enemies.Get(1, EnemyTier.Easy), PlayerDice(), new Random(5),
                leverage, startingHealth: 100, enemyCards: id => catalog.TryGetValue(id, out var card) ? card : null);

            Assert.That(battle.EnemyDeck, Is.Not.Null);
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1), "refill cycle [1,2] starts at 1");
            Assert.That(Ids(battle.EnemyForecast), Is.EqualTo(new[] { "hit-2", "hit-1" }));
            Assert.That(battle.NextEnemyRefill, Is.EqualTo(2), "cycle [1,2]: the refill after this turn");
            Assert.That(battle.NextEnemyRefill, Is.EqualTo(battle.EnemyDeck.NextRefillCount));
            Assert.That(battle.EnemyDiceFaces, Is.SameAs(battle.EnemyDeck.DiceFaces));
            Assert.That(battle.EnemyDiceFaces.Count, Is.EqualTo(4));
            Assert.That(battle.EnemyDiceFaces.All(die => die.SequenceEqual(new[] { 3, 3, 3, 3, 3, 3 })), Is.True, "row constants, unchanged by the phase");
            battle.EnemyDeck.ApplyPhase();
            Assert.That(battle.EnemyDiceFaces.All(die => die.SequenceEqual(new[] { 3, 3, 3, 3, 3, 3 })), Is.True);

            var first = battle.PlayCard(0);
            Assert.That(first.EnemyTurn, Is.Not.Null);
            Assert.That(Ids(first.EnemyTurn.Plays.Select(play => play.Card)), Is.EqualTo(new[] { "hit-2", "hit-1" }), "forecast = actual");
            Assert.That(first.EnemyTurn.HitTotal, Is.EqualTo(new BigInteger(9)), "(3 + 3) + 3");
            Assert.That(first.EnemyAttackRolls, Is.EqualTo(new BigInteger[] { 3, 3, 3 }));
            Assert.That(first.EnemyDamage, Is.EqualTo(balance.Rules.ScaleEnemyAttack(9, leverage)));
            Assert.That(first.EnemyDamage, Is.EqualTo(new BigInteger(leverage == 10 ? 9 : 14)), "9 × 1.5 = 13.5 rounds up once");
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(2), "next refill value");
            Assert.That(battle.NextEnemyRefill, Is.EqualTo(1), "and the one after wraps around");

            var second = battle.PlayCard(0);
            Assert.That(second.EnemyTurn, Is.Null);
            Assert.That(battle.RemainingEnemyCount, Is.EqualTo(1));
            var pass = battle.Pass();
            Assert.That(pass.EnemyTurn, Is.Not.Null, "pass acts at once");
            Assert.That(battle.IncomingDamage, Is.EqualTo(first.EnemyDamage + pass.EnemyDamage));
        }

        [Test]
        public void DiceEnemyKeepsTheAttackDiceRoll()
        {
            var balance = Balance(null);
            var battle = BattleState.Start(balance, balance.Enemies.Get(1, EnemyTier.Easy), PlayerDice(), new Random(5), 10,
                startingHealth: 100);
            Assert.That(battle.EnemyDeck, Is.Null);
            Assert.That(battle.EnemyForecast, Is.Empty);
            Assert.That(battle.NextEnemyRefill, Is.Null, "attack-dice enemies have no refill");
            Assert.That(battle.EnemyDiceFaces, Is.Null);
            var pass = battle.Pass();
            Assert.That(pass.EnemyTurn, Is.Null);
            Assert.That(pass.EnemyAttackRolls.Count, Is.EqualTo(1));
        }

        private static CombatData Balance(EnemyDeckSpec easyDeck)
        {
            var rows = Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier => new EnemyDefinition(
                $"enemy-{tier}", 1, tier, 1000, 3, 1, new[] { 1, 1, 1, 1, 1, 1 },
                deck: tier == EnemyTier.Easy ? easyDeck : null));
            return new CombatData(new CombatRules(30, 10, 50, 1, 5, 2), new EnemyCatalog(rows, new[] { EnemyTier.Easy }),
                new CardDefinition("basic", 3, new[] { new CardStep(1, hit: CardHit.Full) }), new BattleSetup(4, 4));
        }

        private static Game.Core.Dice.SixSidedDie[] PlayerDice() =>
            Enumerable.Repeat(new Game.Core.Dice.SixSidedDie(2, 2, 2, 2, 2, 2), 4).ToArray();

        private static EnemyDeckDefinition Deck(CardDefinition[] cards, EnemyCardOrder order, EnemyRefillPattern refill,
            EnemyPlayPattern plays, EnemyChain[] chains = null, int phasePlayBonus = 0, EnemyRefillPattern phaseRefill = null) =>
            new EnemyDeckDefinition(cards, order, refill, plays, Flat(1), chains, phasePlayBonus, phaseRefill);

        private static int[][] Flat(int face) => Enumerable.Range(0, 4).Select(_ => Enumerable.Repeat(face, 6).ToArray()).ToArray();

        // 주사위 1~dice번을 차례로 그대로 치는 카드(조건 없음).
        private static CardDefinition Card(string id, int dice) =>
            new CardDefinition(id, 3, Enumerable.Range(1, dice).Select(die => new CardStep(die, hit: CardHit.Full)));

        private static string[] Ids(System.Collections.Generic.IEnumerable<CardDefinition> cards) => cards.Select(card => card.Id).ToArray();
    }
}
