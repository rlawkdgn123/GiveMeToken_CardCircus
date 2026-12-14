using System.Collections.Generic;
using System.Numerics;

namespace Game.Core.Combat
{
    public enum BattleStatus
    {
        Ongoing,
        Won,
        Dead
    }

    public sealed class BattleCard
    {
        public int InstanceId { get; }
        public CardDefinition Definition { get; }

        internal BattleCard(int instanceId, CardDefinition definition)
        {
            InstanceId = instanceId;
            Definition = definition;
        }
    }

    public readonly struct CardPlayPreview
    {
        public BattleCard Card { get; }
        public int Cost => Card.Definition.Cost;
        public BigInteger HealthAfterPayment { get; }
        public bool WouldBeFatal => HealthAfterPayment <= 0;
        public bool HasSupportedEffect { get; }

        internal CardPlayPreview(BattleCard card, BigInteger playerHealth, bool hasSupportedEffect)
        {
            Card = card;
            HealthAfterPayment = playerHealth - card.Definition.Cost;
            HasSupportedEffect = hasSupportedEffect;
        }
    }

    public sealed class BattleActionResult
    {
        public BattleCard Card { get; }
        public int PaidCost => Card?.Definition.Cost ?? 0;
        public IReadOnlyList<BigInteger> PlayerRolls { get; }
        public IReadOnlyList<BigInteger> AdjustedPlayerRolls { get; }
        public BigInteger CardDamage { get; }
        public bool EnemyAttacked { get; }
        public BigInteger EnemyDamage { get; }
        public BigInteger VictoryReward { get; }
        public BattleStatus Status { get; }

        internal BattleActionResult(BattleCard card, IReadOnlyList<BigInteger> playerRolls,
            BigInteger cardDamage, bool enemyAttacked, BigInteger enemyDamage, BigInteger victoryReward,
            BattleStatus status, IReadOnlyList<BigInteger> adjustedPlayerRolls = null)
        {
            Card = card;
            PlayerRolls = playerRolls;
            AdjustedPlayerRolls = adjustedPlayerRolls ?? playerRolls;
            CardDamage = cardDamage;
            EnemyAttacked = enemyAttacked;
            EnemyDamage = enemyDamage;
            VictoryReward = victoryReward;
            Status = status;
        }
    }
}
