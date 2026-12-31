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
        public int Preservation { get; internal set; }
        public int Retentions { get; internal set; }
        public int DiscardCount { get; internal set; }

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
        public int Cost { get; }
        public BigInteger HealthAfterPayment => payment.HealthAfterPayment;
        public bool CanAfford => HealthAfterPayment >= 0;
        public bool WouldBeFatal => payment.WouldBeFatal;

        /// <summary>
        /// 호환용: 모든 카드(효과 없는 00번 카드 포함)는 낼 수 있어 늘 true다. 옛 「효과 미구현 카드」 개념은 T105로 사라졌다.
        /// </summary>
        public bool HasSupportedEffect => true;

        internal CardPlayPreview(BattleCard card, BigInteger playerHealth, int? cost = null)
        {
            Card = card;
            Cost = cost ?? card.Definition.Cost;
            payment = new HealthPaymentPreview(playerHealth, Cost);
        }
    }

    /// <summary>
    /// 전투 행동 하나(카드 한 장 내기 또는 패스)의 결과. 카드 결과는 <see cref="Evaluation"/>의 순서 있는 기록 목록이고,
    /// 카드가 끝난 뒤 적 턴이 이어졌으면 <see cref="EnemyAttacked"/>와 적 턴 값이 채워진다(T105, CARD_SET_1 6-2).
    /// </summary>
    public sealed class BattleActionResult
    {
        public BattleCard Card { get; internal set; }
        public CardSubmission Submission { get; internal set; }
        public IReadOnlyList<int> EchoInstanceIds { get; internal set; } = Array.Empty<int>();
        public int AppliedWarmup { get; internal set; }
        public int PaidCost { get; internal set; }

        private static readonly IReadOnlyList<PileMove> NoMoves = Array.AsReadOnly(Array.Empty<PileMove>());

        /// <summary>비용 지불 직후의 드로우 더미 장수(낸 카드는 어느 더미에도 없다). 패스는 지금 장수. 결제 사망이면 호출 전 장수(아무것도 안 움직인다).</summary>
        public int DrawCountAtSubmit { get; internal set; }

        /// <summary>비용 지불 직후의 버린 더미 장수(낸 카드는 어느 더미에도 없다). 패스·결제 사망이면 호출 전 장수.</summary>
        public int DiscardCountAtSubmit { get; internal set; }

        /// <summary>
        /// 이 행동에서 일어난 더미 이동의 불변 스냅샷(일어난 순서 그대로): HandDiscarded → [Reshuffled] → Drawn(0~4장, 중간에 섞기가 있으면 그 자리에) → PlayedDiscarded.
        /// 패스·결제 사망이면 빈 목록. PlayCard 안에서 값으로 기록해 읽기 전용 목록으로 굳힌 것이라 살아 있는 더미를 가리키지 않는다.
        /// 전투 시작 섞기와 시작 손패는 여기 없고 <see cref="BattleState.Hand"/>로 읽는다. 카드 효과가 굴림 도중 더미를 바꾸게 되면 이 계약을 아트와 다시 연다.
        /// </summary>
        public IReadOnlyList<PileMove> PileMoves { get; internal set; } = NoMoves;

        /// <summary>
        /// 카드 평가 기록(주사위 결과 항목과 after 사건 항목이 일어난 순서대로 섞인 목록 + 합계). 패스·결제 사망이면 항목 없는 빈 기록이다.
        /// </summary>
        public CardEvaluation Evaluation { get; internal set; }

        /// <summary>낸 카드의 주사위 수 k. 패스면 0.</summary>
        public int CardDiceCount => Card?.Definition.DiceCount ?? 0;

        /// <summary>적의 인력이 0 이하가 되어 카드가 거기서 끝났고 하지 않은 단계가 남았는가.</summary>
        public bool CardStoppedEarly => Evaluation.StoppedEarly;

        /// <summary>카드가 준 피해 합(막힌 양 포함: 공 결과 + 추가 피해 + 무작위 피해).</summary>
        public BigInteger CardDamage => Evaluation.DamageDealt;

        /// <summary>카드 피해 중 적 방어도가 막은 양.</summary>
        public BigInteger CardBlocked => Evaluation.Blocked;

        /// <summary>카드 피해 중 인력을 깎은 양(막히지 않은 합). 오버킬 판정에 쓴다.</summary>
        public BigInteger CardUnblocked => Evaluation.Unblocked;

        /// <summary>카드가 얻은 플레이어 방어도(수 결과 + 추가 방어도).</summary>
        public BigInteger CardBlockGained => Evaluation.BlockGained;

        /// <summary>카드가 끝난 직후의 PlayerBlock(적 턴이 이어지기 전).</summary>
        public BigInteger PlayerBlockAfterCard => Evaluation.OwnBlockAfter;

        /// <summary>카드가 끝난 직후의 EnemyBlock(적 턴이 이어지기 전).</summary>
        public BigInteger EnemyBlockAfterCard => Evaluation.OpponentBlockAfter;

        /// <summary>이 행동이 모두 끝난 뒤의 PlayerBlock(적 턴이 있었으면 0).</summary>
        public BigInteger PlayerBlockAfter { get; internal set; }

        /// <summary>이 행동이 모두 끝난 뒤의 EnemyBlock(적 턴이 있었으면 적이 새로 얻은 방어도).</summary>
        public BigInteger EnemyBlockAfter { get; internal set; }

        /// <summary>사용 기록마다 처음 굴린 값(재굴림 반영, 호환용). 재사용·n번 굴리기를 반영하면 주사위 수보다 길 수 있다.</summary>
        public IReadOnlyList<BigInteger> PlayerRolls => Evaluation.RawRolls;

        /// <summary>PlayerRolls와 같은 길이. 예약 보정과 효과를 적용한 뒤의 눈.</summary>
        public IReadOnlyList<BigInteger> AdjustedPlayerRolls => Evaluation.AdjustedRolls;

        public bool EnemyAttacked { get; internal set; }

        /// <summary>
        /// 적이 굴린 순서대로의 실제 눈(적 덱이면 낸 카드들의 사용 기록 원래 눈을 이어 붙인 것). 공격이 없으면 빈 목록이다.
        /// </summary>
        public IReadOnlyList<BigInteger> EnemyAttackRolls { get; internal set; } = Array.Empty<BigInteger>();

        /// <summary>적 턴의 타격 합 S(레버리지 전). 공격이 없으면 0.</summary>
        public BigInteger EnemyHitTotal { get; internal set; }

        /// <summary>적 턴의 최종 피해 = ceil(S × 레버리지). PlayerBlock이 막기 전 값이다.</summary>
        public BigInteger EnemyDamage { get; internal set; }

        /// <summary>적 턴 피해 중 PlayerBlock이 막은 양.</summary>
        public BigInteger EnemyBlockedByPlayer { get; internal set; }

        /// <summary>적 턴으로 실제로 줄어든 체력(EnemyDamage − EnemyBlockedByPlayer).</summary>
        public BigInteger EnemyHealthLost { get; internal set; }

        /// <summary>적이 이번 턴에 새로 얻은 방어도(적 턴이 없었으면 0). 공격 주사위 적은 늘 0.</summary>
        public BigInteger EnemyBlockGained { get; internal set; }

        public BigInteger VictoryReward { get; internal set; }

        /// <summary>오버킬: 이 카드의 막히지 않은 피해 합이 카드 시작 때 적 인력보다 컸는가(막힌 양은 세지 않는다).</summary>
        public bool DidOverkill { get; internal set; }

        public IReadOnlyList<DieReroll> Rerolls { get; internal set; } = Array.Empty<DieReroll>();
        public BossPhaseTransition PhaseTransition { get; internal set; }
        public BattleStatus Status { get; internal set; }

        /// <summary>
        /// 적 덱 행(N40)이 이번에 행동했으면 그 턴의 기록(카드별 기록, 타격 합 S, 최종 피해, 막힌 양, 체력 감소, 적 방어도, 리필, 다음 예고).
        /// 공격 주사위 적이거나 행동하지 않았으면 null.
        /// </summary>
        public EnemyTurnResult EnemyTurn { get; internal set; }

        internal BattleActionResult()
        {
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
