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

        /// <summary>
        /// 카드가 실제로 굴린 주사위의 눈(1번부터 순서대로, 재굴림 반영). 길이는 1~k이며 카드 중간에 적이 죽으면
        /// k보다 짧다(N33). 결제로 사망했거나 패스면 빈 목록이다.
        /// </summary>
        public IReadOnlyList<BigInteger> PlayerRolls { get; }

        /// <summary>PlayerRolls와 같은 길이. 예약 보정과 규칙을 적용한 뒤의 눈.</summary>
        public IReadOnlyList<BigInteger> AdjustedPlayerRolls { get; }

        /// <summary>낸 카드의 주사위 수 k. 패스면 0.</summary>
        public int CardDiceCount => Card?.Definition.DiceCount ?? 0;

        /// <summary>적이 죽어 카드의 남은 주사위를 굴리지 않았는지(PlayerRolls.Count &lt; CardDiceCount).</summary>
        public bool CardStoppedEarly { get; }

        /// <summary>타격 순서대로의 결과(주사위 번호, 보정된 눈, 피해). 준비 주사위는 없다.</summary>
        public IReadOnlyList<CardHitResult> CardHits { get; }

        /// <summary>CardHits 피해의 합.</summary>
        public BigInteger CardDamage { get; }
        public bool EnemyAttacked => EnemyAttackRolls.Count > 0;
        /// <summary>
        /// 적이 굴린 순서대로 기록한 실제 눈. 공격이 없으면 빈 목록이다.
        /// 눈의 합은 레버리지 적용 전 공격값이며, EnemyDamage는 합에 레버리지를 곱하고 올림한 최종 피해다.
        /// </summary>
        public IReadOnlyList<BigInteger> EnemyAttackRolls { get; }
        public BigInteger EnemyDamage { get; }
        public BigInteger VictoryReward { get; }
        public bool DidOverkill { get; }
        public IReadOnlyList<DieReroll> Rerolls { get; }
        public BossPhaseTransition PhaseTransition { get; }
        public BattleStatus Status { get; }

        /// <summary>
        /// 적 덱 행(N40)이 이번에 행동했으면 그 턴의 기록(낸 카드·주사위·타격 목록, 타격 합 S, 리필, 다음 예고).
        /// 이때 EnemyAttackRolls는 낸 카드들의 굴림을 이어 붙인 것이고, EnemyDamage = ceil(S × 레버리지)다(눈의 합이 아니라 타격 합 기준).
        /// 공격 주사위 적이거나 행동하지 않았으면 null.
        /// </summary>
        public EnemyTurnResult EnemyTurn { get; }

        internal BattleActionResult(BattleCard card, IReadOnlyList<BigInteger> playerRolls,
            BigInteger cardDamage, IReadOnlyList<BigInteger> enemyAttackRolls, BigInteger enemyDamage, BigInteger victoryReward,
            BattleStatus status, IReadOnlyList<BigInteger> adjustedPlayerRolls = null,
            IReadOnlyList<DieReroll> rerolls = null, BossPhaseTransition phaseTransition = null,
            bool didOverkill = false, IReadOnlyList<CardHitResult> cardHits = null, bool cardStoppedEarly = false,
            EnemyTurnResult enemyTurn = null)
        {
            EnemyTurn = enemyTurn;
            Card = card;
            PlayerRolls = playerRolls;
            AdjustedPlayerRolls = adjustedPlayerRolls ?? playerRolls;
            CardHits = cardHits ?? Array.Empty<CardHitResult>();
            CardStoppedEarly = cardStoppedEarly;
            CardDamage = cardDamage;
            EnemyAttackRolls = enemyAttackRolls;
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
