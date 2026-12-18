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
    }
}
