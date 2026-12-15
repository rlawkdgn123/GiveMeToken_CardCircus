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
        public void DefaultResourcesLoadBalanceRowsAndBaseCard()
        {
            var balance = CombatDataLoader.LoadDefault();
            Assert.That(balance.Rules.StartingHealth, Is.EqualTo(30));
            Assert.That(balance.Rules.MinimumLeverageTenths, Is.EqualTo(10));
            Assert.That(balance.Rules.MaximumLeverageTenths, Is.EqualTo(50));
            Assert.That(balance.Rules.LeverageStepTenths, Is.EqualTo(1));
            Assert.That(balance.Rules.BossFaceBonus, Is.EqualTo(2));
            Assert.That(balance.BaseCard.Cost, Is.EqualTo(3));
            Assert.That(balance.BaseCard.DiceCount, Is.EqualTo(1));
            Assert.That(balance.BaseCard.Steps[0].Rules, Is.Empty);
            Assert.That(balance.BaseCard.Steps[0].Hit.Numerator, Is.EqualTo(System.Numerics.BigInteger.One));
            Assert.That(balance.BaseCard.Steps[0].Hit.Denominator, Is.EqualTo(System.Numerics.BigInteger.One));
            Assert.That(balance.Enemies.All.Count, Is.EqualTo(15));

            var elite = balance.Enemies.Get(3, EnemyTier.Elite);
            Assert.That(elite.Manpower, Is.EqualTo(70));
            Assert.That(elite.CardsPerAction, Is.EqualTo(2));
            Assert.That(elite.AttackDiceCount, Is.EqualTo(2));
            Assert.That(elite.AttackFaces, Is.EqualTo(new[] { 4, 5, 5, 6, 6, 7 }));
            Assert.That(elite.IsActionDueAfterCard(0), Is.False);
            Assert.That(elite.IsActionDueAfterCard(1), Is.False);
            Assert.That(elite.IsActionDueAfterCard(2), Is.True);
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
