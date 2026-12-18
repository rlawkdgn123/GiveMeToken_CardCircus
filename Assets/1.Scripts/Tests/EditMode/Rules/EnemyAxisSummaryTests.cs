using Game.App.Simulation;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    // 적 덱 다섯 축 요약(App/Simulation/EnemyAxisSummary). EnemyDeckTests에서 옮겼다: Game.App에 기대므로 코어 전용 테스트와 분리한다(T105 W3).
    public sealed class EnemyAxisSummaryTests
    {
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

        // N40-LIVE: 덱 행(45행 모두)도 옛 공격 필드와 bossPhase(공격 주사위 수·행동 카드 수)를 휴면값으로 갖고 있다. 덱 행의 다섯 축 글은 덱의 값과
        // 전환 효과(전환 뒤 리필·연속 제출 +n)만 쓰고, 그 휴면값은 어느 칸에도 나오지 않는다(옛 공격 주사위 행만 「전환 뒤 n개」를 쓴다).
        [Test]
        public void AxisSummaryOfDeckRowsNeverShowsTheDormantAttackFieldsOrBossPhaseValues()
        {
            var faces = new[] { new[] { 0, 1, 1, 2, 2, 3 }, new[] { 0, 1, 1, 2, 2, 3 }, new[] { 0, 1, 1, 2, 2, 3 }, new[] { 0, 1, 1, 2, 2, 3 } };
            var dormantPhase = new BossPhase(50, 7, 9); // 눈에 띄는 값: 7장·9개가 글에 나오면 휴면값이 샌 것
            var effects = new EnemyDeckSpec(faces, new[] { "a", "b", "c" }, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 2 },
                new[] { 2 }, phasePlayBonus: 1);
            var withBonus = EnemyAxisSummary.Describe(new EnemyDefinition("boss-2-order-1", 1, EnemyTier.Boss, 29, 5, 6,
                new[] { 4, 4, 4, 4, 4, 4 }, bossPhase: dormantPhase, bossOf: 2, deck: effects));
            Assert.That(withBonus.Dice, Is.EqualTo("4개 [0,1,1,2,2,3]"), "the deck dice, not the dormant attack dice count");
            Assert.That(withBonus.Count, Is.EqualTo("고정 2"), "no dormant 「전환 뒤 7」");
            Assert.That(withBonus.Plays, Is.EqualTo("2 (전환 뒤 +1)"));

            var phaseRefill = new EnemyDeckSpec(faces, new[] { "a", "b", "c" }, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 2 },
                new[] { 1 }, phaseRefill: EnemyRefillPattern.Fixed(1));
            var withRefill = EnemyAxisSummary.Describe(new EnemyDefinition("boss-3-order-1", 1, EnemyTier.Boss, 24, 5, 6,
                new[] { 4, 4, 4, 4, 4, 4 }, bossPhase: dormantPhase, bossOf: 3, deck: phaseRefill));
            Assert.That(withRefill.Count, Is.EqualTo("고정 2 (전환 뒤 고정 1)"), "the transition effect comes from the deck row");
            Assert.That(withRefill.Plays, Is.EqualTo("1"));

            var noEffect = EnemyAxisSummary.Describe(new EnemyDefinition("boss-1-order-1", 1, EnemyTier.Boss, 36, 5, 6,
                new[] { 4, 4, 4, 4, 4, 4 }, bossPhase: dormantPhase, bossOf: 1,
                deck: new EnemyDeckSpec(faces, new[] { "a", "b", "c" }, EnemyCardOrder.Shuffle, EnemyRefillShape.Fixed, new[] { 2 }, new[] { 2 })));
            Assert.That(new[] { noEffect.Dice, noEffect.Cards, noEffect.Pattern, noEffect.Count, noEffect.Plays },
                Has.None.Contains("전환"), "a deck row without transition effects mentions none, whatever its bossPhase says");
            foreach (var text in new[] { withBonus.Dice, withBonus.Count, withBonus.Plays, withRefill.Dice, withRefill.Count, withRefill.Plays })
                Assert.That(text, Does.Not.Contain("7").And.Not.Contain("9개").And.Not.Contain("6개"), text);
        }
    }
}
