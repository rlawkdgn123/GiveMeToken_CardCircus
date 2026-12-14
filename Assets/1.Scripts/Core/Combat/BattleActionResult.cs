using System;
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
        private readonly HealthPaymentPreview payment;

        public BattleCard Card { get; }
        public int Cost => Card.Definition.Cost;
        public BigInteger HealthAfterPayment => payment.HealthAfterPayment;
        public bool WouldBeFatal => payment.WouldBeFatal;
        public bool HasSupportedEffect { get; }

        internal CardPlayPreview(BattleCard card, BigInteger playerHealth, bool hasSupportedEffect)
        {
            Card = card;
            payment = new HealthPaymentPreview(playerHealth, card.Definition.Cost);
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
        public bool DidOverkill { get; }
        public IReadOnlyList<DieReroll> Rerolls { get; }
        public BossPhaseTransition PhaseTransition { get; }
        public BattleStatus Status { get; }

        internal BattleActionResult(BattleCard card, IReadOnlyList<BigInteger> playerRolls,
            BigInteger cardDamage, bool enemyAttacked, BigInteger enemyDamage, BigInteger victoryReward,
            BattleStatus status, IReadOnlyList<BigInteger> adjustedPlayerRolls = null,
            IReadOnlyList<DieReroll> rerolls = null, BossPhaseTransition phaseTransition = null,
            bool didOverkill = false)
        {
            Card = card;
            PlayerRolls = playerRolls;
            AdjustedPlayerRolls = adjustedPlayerRolls ?? playerRolls;
            CardDamage = cardDamage;
            EnemyAttacked = enemyAttacked;
            EnemyDamage = enemyDamage;
            VictoryReward = victoryReward;
            DidOverkill = didOverkill;
            Rerolls = rerolls ?? Array.Empty<DieReroll>();
            PhaseTransition = phaseTransition;
            Status = status;
        }
    }

    public readonly struct DieReroll
    {
        public int DieNumber { get; }
        public BigInteger InitialFace { get; }
        public BigInteger FinalFace { get; }
        public int StacksBefore { get; }
        public int StacksAfter { get; }

        internal DieReroll(int dieNumber, BigInteger initialFace, BigInteger finalFace, int stacksBefore, int stacksAfter)
        {
            DieNumber = dieNumber;
            InitialFace = initialFace;
            FinalFace = finalFace;
            StacksBefore = stacksBefore;
            StacksAfter = stacksAfter;
        }
    }

    public sealed class BossPhaseTransition
    {
        public int PreviousCardsPerAction { get; }
        public int CurrentCardsPerAction { get; }
        public int PreviousAttackDiceCount { get; }
        public int CurrentAttackDiceCount { get; }
        public int PreviousRemainingCount { get; }
        public int CurrentRemainingCount { get; }

        internal BossPhaseTransition(EnemyDefinition enemy, BossPhase phase, int previousRemainingCount, int currentRemainingCount)
        {
            PreviousCardsPerAction = enemy.CardsPerAction;
            CurrentCardsPerAction = phase.CardsPerAction;
            PreviousAttackDiceCount = enemy.AttackDiceCount;
            CurrentAttackDiceCount = phase.AttackDiceCount;
            PreviousRemainingCount = previousRemainingCount;
            CurrentRemainingCount = currentRemainingCount;
        }
    }
}
