using System.Linq;
using Game.Core.Combat;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>보스 행 데이터 값(Resources, Unity 에디터 테스트 전용): 보스 2·3의 전환 수치와 보상.</summary>
    public sealed class BossDataTests
    {
        [Test]
        public void DefaultDataAddsPhasesOnlyToBossesTwoAndThree()
        {
            var balance = CombatDataLoader.LoadDefault();
            Assert.That(balance.BossRewards.RerollStacks, Is.EqualTo(20));
            Assert.That(balance.BossRewards.InnovationChoices, Is.EqualTo(3));
            Assert.That(balance.Enemies.All.Where(enemy => enemy.Tier != EnemyTier.Boss)
                .All(enemy => enemy.BossPhase == null), Is.True);
            Assert.That(balance.Enemies.Get(1, EnemyTier.Boss).BossPhase, Is.Null);

            var second = balance.Enemies.Get(2, EnemyTier.Boss);
            Assert.That(second.Manpower, Is.EqualTo(72));
            Assert.That(second.BossPhase.HealthThresholdPercent, Is.EqualTo(50));
            Assert.That(second.BossPhase.CardsPerAction, Is.EqualTo(2));
            Assert.That(second.BossPhase.AttackDiceCount, Is.EqualTo(3));

            var third = balance.Enemies.Get(3, EnemyTier.Boss);
            Assert.That(third.Manpower, Is.EqualTo(128));
            Assert.That(third.BossPhase.HealthThresholdPercent, Is.EqualTo(50));
            Assert.That(third.BossPhase.CardsPerAction, Is.EqualTo(1));
            Assert.That(third.BossPhase.AttackDiceCount, Is.EqualTo(2));
        }
    }
}
