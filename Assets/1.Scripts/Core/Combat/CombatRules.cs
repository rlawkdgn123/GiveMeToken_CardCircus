using System;
using System.Numerics;

namespace Game.Core.Combat
{
    public sealed class CombatRules
    {
        private const int TenthsPerUnit = 10;
        private const int ThousandthsPerUnit = 1000;

        public int StartingHealth { get; }
        public int MinimumLeverageTenths { get; }
        public int MaximumLeverageTenths { get; }
        public int LeverageStepTenths { get; }
        public int OverkillReward { get; }
        public int BossFaceBonus { get; }
        /// <summary>레버리지가 1.0 오를 때 늘어나는 승리 보상(%). 100이면 보상도 배율 그대로, 50이면 3.0배에서 보상 2.0배(T148).</summary>
        public int LeverageRewardPercent { get; }

        public CombatRules(int startingHealth, int minimumLeverageTenths, int maximumLeverageTenths,
            int leverageStepTenths, int overkillReward, int bossFaceBonus, int leverageRewardPercent = 100)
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
            if (leverageRewardPercent < 0 || leverageRewardPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(leverageRewardPercent));

            StartingHealth = startingHealth;
            MinimumLeverageTenths = minimumLeverageTenths;
            MaximumLeverageTenths = maximumLeverageTenths;
            LeverageStepTenths = leverageStepTenths;
            OverkillReward = overkillReward;
            BossFaceBonus = bossFaceBonus;
            LeverageRewardPercent = leverageRewardPercent;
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

            return (reward * RewardFactorThousandths(leverageTenths) + ThousandthsPerUnit - 1) / ThousandthsPerUnit;
        }

        /// <summary>승리 보상에 곱하는 값(1000 = 1.0). 1 + (L − 1) × 보상 증가율. 적 피해는 L 그대로, 보상은 이 값을 쓴다.</summary>
        public int RewardFactorThousandths(int leverageTenths)
        {
            if (!IsValidLeverage(leverageTenths))
                throw new ArgumentOutOfRangeException(nameof(leverageTenths));

            return ThousandthsPerUnit + (leverageTenths - TenthsPerUnit) * LeverageRewardPercent;
        }

        private BigInteger ScaleAndRoundUp(BigInteger value, int leverageTenths)
        {
            if (!IsValidLeverage(leverageTenths))
                throw new ArgumentOutOfRangeException(nameof(leverageTenths));

            return (value * leverageTenths + TenthsPerUnit - 1) / TenthsPerUnit;
        }
    }
}
