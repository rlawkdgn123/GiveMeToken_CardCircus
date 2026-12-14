using System;
using System.Numerics;

namespace Game.Core.Combat
{
    public sealed class CombatRules
    {
        private const int TenthsPerUnit = 10;

        public int StartingHealth { get; }
        public int MinimumLeverageTenths { get; }
        public int MaximumLeverageTenths { get; }
        public int LeverageStepTenths { get; }
        public int OverkillReward { get; }
        public int BossFaceBonus { get; }

        public CombatRules(int startingHealth, int minimumLeverageTenths, int maximumLeverageTenths,
            int leverageStepTenths, int overkillReward, int bossFaceBonus)
        {
            if (startingHealth <= 0)
                throw new ArgumentOutOfRangeException(nameof(startingHealth));
            if (minimumLeverageTenths <= 0 || maximumLeverageTenths < minimumLeverageTenths)
                throw new ArgumentException("Leverage must have a positive, ascending range.");
            if (leverageStepTenths <= 0 ||
                (maximumLeverageTenths - minimumLeverageTenths) % leverageStepTenths != 0)
                throw new ArgumentOutOfRangeException(nameof(leverageStepTenths));
            if (overkillReward < 0)
                throw new ArgumentOutOfRangeException(nameof(overkillReward));
            if (bossFaceBonus < 0)
                throw new ArgumentOutOfRangeException(nameof(bossFaceBonus));

            StartingHealth = startingHealth;
            MinimumLeverageTenths = minimumLeverageTenths;
            MaximumLeverageTenths = maximumLeverageTenths;
            LeverageStepTenths = leverageStepTenths;
            OverkillReward = overkillReward;
            BossFaceBonus = bossFaceBonus;
        }

        public BigInteger ScaleEnemyAttack(BigInteger unscaledDamage, int leverageTenths)
        {
            if (unscaledDamage < 0)
                throw new ArgumentOutOfRangeException(nameof(unscaledDamage));

            return ScaleAndRoundUp(unscaledDamage, leverageTenths);
        }

        public bool IsValidLeverage(int leverageTenths)
        {
            return leverageTenths >= MinimumLeverageTenths &&
                leverageTenths <= MaximumLeverageTenths &&
                (leverageTenths - MinimumLeverageTenths) % LeverageStepTenths == 0;
        }

        public BigInteger VictoryReward(BigInteger initialEnemyManpower, BigInteger manpowerBeforeFinishingHit,
            BigInteger finishingDamage, int leverageTenths)
        {
            if (initialEnemyManpower <= 0)
                throw new ArgumentOutOfRangeException(nameof(initialEnemyManpower));
            if (manpowerBeforeFinishingHit <= 0 || manpowerBeforeFinishingHit > initialEnemyManpower)
                throw new ArgumentOutOfRangeException(nameof(manpowerBeforeFinishingHit));
            if (finishingDamage < manpowerBeforeFinishingHit)
                throw new ArgumentOutOfRangeException(nameof(finishingDamage), "The finishing hit must defeat the enemy.");

            BigInteger reward = initialEnemyManpower;
            if (finishingDamage > manpowerBeforeFinishingHit)
                reward += OverkillReward;

            return ScaleAndRoundUp(reward, leverageTenths);
        }

        private BigInteger ScaleAndRoundUp(BigInteger value, int leverageTenths)
        {
            if (!IsValidLeverage(leverageTenths))
                throw new ArgumentOutOfRangeException(nameof(leverageTenths));

            return (value * leverageTenths + TenthsPerUnit - 1) / TenthsPerUnit;
        }
    }
}
