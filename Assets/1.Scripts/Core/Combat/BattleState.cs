using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Dice;

namespace Game.Core.Combat
{
    public sealed partial class BattleState
    {
        private readonly CombatData balance;
        private readonly SixSidedDie[] dice;
        private readonly Random random;
        private readonly BigInteger baseCardFaceBonus;
        private readonly int handSize;
        private readonly Queue<BattleCard> drawPile = new Queue<BattleCard>();
        private readonly List<BattleCard> hand = new List<BattleCard>();
        private readonly List<BattleCard> discardPile = new List<BattleCard>();
        private readonly List<BattleCard> exhausted = new List<BattleCard>();
        public IReadOnlyList<BattleCard> Exhausted { get; }
        public int Momentum { get => Self.Momentum; private set => Self.Momentum = value; }
        public int Warmup { get => Self.Warmup; private set => Self.Warmup = value; }
        private readonly EnemyDeckState enemyDeck;
        private List<PileMove> recording; // PlayCard가 더미 이동을 기록하는 동안만 가리킨다(아닐 땐 null)

        public EnemyDefinition Enemy { get; }
        public int LeverageTenths { get; }
        public BigInteger PlayerHealth { get; private set; }
        public BigInteger EnemyManpower { get; private set; }

        /// <summary>
        /// 플레이어 방어도(T99). 전투 시작 0, 수 결과·추가 방어도로 쌓이고, 다음 적 행동의 피해(ceil(타격 합 × L))를 먼저 막는다.
        /// 그 적 행동이 끝나면 0이 된다. 화면 숫자는 이 값 그대로다.
        /// </summary>
        public BigInteger PlayerBlock { get; private set; }

        /// <summary>
        /// 적 방어도(T99). 전투 시작 0, 적 행동 시작 때 0이 된 뒤 그 행동의 수 결과·추가 방어도로 쌓이며,
        /// 다음 적 행동 시작까지 플레이어의 피해를 인력보다 먼저 막는다. 공격 주사위 적은 늘 0이다.
        /// </summary>
        public BigInteger EnemyBlock { get; private set; }

        public int RemainingEnemyCount { get; private set; }
        public int CurrentCardsPerAction => IsBossPhaseActive ? Enemy.BossPhase.CardsPerAction : Enemy.CardsPerAction;
        public int CurrentAttackDiceCount => IsBossPhaseActive ? Enemy.BossPhase.AttackDiceCount : Enemy.AttackDiceCount;
        public int RemainingRerollStacks { get; private set; }
        public int CardsSubmitted { get; private set; }

        /// <summary>
        /// 이 전투에서 받은 피해의 합 = 적 턴으로 실제로 줄어든 체력(PlayerBlock이 막은 양은 뺀다). 이벤트 피해 목표·벤치마크가 읽는다.
        /// </summary>
        public BigInteger IncomingDamage { get; private set; }

        public BigInteger VictoryReward { get; private set; }

        /// <summary>
        /// 승리 때 일반 승리 보상을 체력에 더하는 전투인가. 이벤트 전투(T83, BOSS_EVENT_1 5-1)는 false라
        /// VictoryReward가 0이고 전투 안 체력에도 더하지 않는다(끝나면 진입 체력으로 복원).
        /// </summary>
        public bool GrantsVictoryReward { get; }

        /// <summary>마지막으로 이긴 카드가 오버킬(막히지 않은 피해 합 &gt; 카드 시작 때 인력)이었는가.</summary>
        public bool DidOverkill { get; private set; }

        public bool IsBossPhaseActive { get; private set; }
        public BattleStatus Status { get; private set; }
        public IReadOnlyList<BattleCard> Hand { get; }
        public IReadOnlyList<BattleCard> DiscardPile { get; }
        public int DrawCount => drawPile.Count;

        /// <summary>
        /// 드로우 더미 카드의 읽기 전용 사본(N37 덱 보기). 실제 순서 그대로이며 0번이 다음에 뽑힐 카드다.
        /// 화면은 T77대로 정렬해 순서를 숨긴다. 부를 때마다 그 시점의 사본을 새로 만든다.
        /// </summary>
        public IReadOnlyList<BattleCard> DrawPileCards => Array.AsReadOnly(drawPile.ToArray());

        /// <summary>적 덱 행(N40)이면 적 덱 상태(예고·남은 카운트·더미 장수), 공격 주사위 적이면 null.</summary>
        public EnemyDeckState EnemyDeck => enemyDeck;

        /// <summary>다음 적 턴에 낼 카드(예고 = 실제). 공격 주사위 적이면 빈 목록.</summary>
        public IReadOnlyList<CardDefinition> EnemyForecast => enemyDeck?.Forecast ?? Array.Empty<CardDefinition>();

        /// <summary>다음 적 턴이 끝나면 채울 카운트(「다음 {1}」). 공격 주사위 적이면 null. 고정 리필 표시는 <see cref="EnemyDeck"/>의 IsRefillFixed.</summary>
        public int? NextEnemyRefill => enemyDeck?.NextRefillCount;

        /// <summary>적 주사위 1~4번의 면 목록(행 정의 값 그대로, 보스 전환도 안 바꿈). 공격 주사위 적이면 null.</summary>
        public IReadOnlyList<IReadOnlyList<int>> EnemyDiceFaces => enemyDeck?.DiceFaces;

        public static BattleState Start(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth = null,
            BigInteger baseCardFaceBonus = default, IEnumerable<CardDefinition> deck = null, int startingRerollStacks = 0,
            bool grantsVictoryReward = true, Func<string, CardDefinition> enemyCards = null, bool shuffleDeck = true)
        {
            return new BattleState(balance, enemy, dice, random, leverageTenths, startingHealth, baseCardFaceBonus, deck,
                startingRerollStacks, grantsVictoryReward, enemyCards, shuffleDeck);
        }

        private BattleState(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth,
            BigInteger baseCardFaceBonus, IEnumerable<CardDefinition> deck, int startingRerollStacks,
            bool grantsVictoryReward, Func<string, CardDefinition> enemyCards, bool shuffleDeck)
        {
            this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
            var setup = balance.BattleSetup ?? throw new InvalidOperationException("Battle setup data is missing.");
            Enemy = enemy ?? throw new ArgumentNullException(nameof(enemy));
            this.dice = (dice ?? throw new ArgumentNullException(nameof(dice))).ToArray();
            if (this.dice.Length != CardEvaluator.DiceCount || this.dice.Any(die => die == null))
                throw new ArgumentException("Combat requires four dice in fixed order.", nameof(dice));
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            if (!balance.Rules.IsValidLeverage(leverageTenths))
                throw new ArgumentOutOfRangeException(nameof(leverageTenths));
            if (startingHealth.HasValue && startingHealth.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(startingHealth));
            if (baseCardFaceBonus < 0)
                throw new ArgumentOutOfRangeException(nameof(baseCardFaceBonus));
            if (startingRerollStacks < 0)
                throw new ArgumentOutOfRangeException(nameof(startingRerollStacks));

            LeverageTenths = leverageTenths;
            GrantsVictoryReward = grantsVictoryReward;
            PlayerHealth = startingHealth ?? balance.Rules.StartingHealth;
            RemainingRerollStacks = startingRerollStacks;
            this.baseCardFaceBonus = baseCardFaceBonus;
            EnemyManpower = Enemy.Manpower;
            RemainingEnemyCount = Enemy.CardsPerAction;
            handSize = setup.OpeningHandCount;
            Hand = hand.AsReadOnly();
            DiscardPile = discardPile.AsReadOnly();
            Exhausted = exhausted.AsReadOnly();
            foreach (var definition in deck ?? balance.CreateStartingDeck())
            {
                if (definition == null)
                    throw new ArgumentException("The deck contains an undefined card.", nameof(deck));
                drawPile.Enqueue(new BattleCard(drawPile.Count, definition));
            }
            if (drawPile.Count < setup.OpeningHandCount)
                throw new ArgumentException("The deck does not contain enough cards for the opening hand.", nameof(deck));

            // T122·D-002: 전투 시작 때 받은 덱의 전투용 사본(위에서 만든 BattleCard 목록)을 전투 난수로 한 번 섞고 위에서 시작 손패를 뽑는다.
            // 호출부가 넘긴 덱 리스트는 바꾸지 않는다. 섞기는 시작 손패 뽑기 전·적 덱 생성 전이라 전투 난수의 첫 소비다.
            // shuffleDeck = false는 고정 순서가 필요한 테스트용이다(덱 순서 그대로 뽑는다).
            if (shuffleDeck)
            {
                var cards = drawPile.ToList();
                Shuffle(cards);
                drawPile.Clear();
                foreach (var card in cards)
                    drawPile.Enqueue(card);
            }

            for (int drawn = 0; drawn < setup.OpeningHandCount; drawn++)
                DrawOne();

            // N40 적 덱: 플레이어 덱을 다 차린 뒤에 만든다(공격 주사위 적의 난수 흐름은 그대로).
            if (Enemy.Deck != null)
            {
                Func<string, CardDefinition> lookup = id => balance.FindEnemyCard(id) ?? enemyCards?.Invoke(id);
                enemyDeck = new EnemyDeckState(Enemy.Deck.Build(lookup), this.random);
                RemainingEnemyCount = enemyDeck.RemainingCount;
            }
        }

        public CardPlayPreview PreviewCard(int handIndex)
        {
            EnsureOngoing();
            if (handIndex < 0 || handIndex >= hand.Count)
                throw new ArgumentOutOfRangeException(nameof(handIndex));

            return new CardPlayPreview(hand[handIndex], PlayerHealth,
                Math.Max(0, hand[handIndex].Definition.Cost + Self.Excess - Self.Saving));
        }

        public BattleActionResult PlayCard(int handIndex)
        {
            var preview = PreviewCard(handIndex);
            // 새 카드 규칙에서 잔액과 같은 비용만 치명 결제가 된다. 이전 실험 데이터는 기존 판정을 유지한다.
            if (preview.Card.Definition.DraftName != null && !preview.CanAfford)
                throw new InvalidOperationException("Not enough chips to play this card.");

            CardsSubmitted++;
            PendingPreservation = Self.Saving = 0;
            // A-005 4: 비용을 치르다 죽으면 Hand·드로우 더미·버린 더미는 호출 전과 같다(아래 버리기·뽑기 전에 끝낸다).
            PlayerHealth = preview.HealthAfterPayment;
            if (PlayerHealth <= 0)
            {
                Status = BattleStatus.Dead;
                var dead = NewResult(preview.Card, EmptyEvaluation(preview.Card.Definition));
                dead.PaidCost = preview.Cost;
                dead.DrawCountAtSubmit = drawPile.Count;
                dead.DiscardCountAtSubmit = discardPile.Count;
                Finish(dead);
                return dead;
            }

            // 결과 스냅샷(PileMoves): 이 행동에서 일어난 더미 이동을 그때그때 값으로 기록하고(살아 있는 더미를 가리키지 않는다) 마지막에 읽기 전용 배열로 굳힌다.
            // 낸 카드는 지금 어느 더미에도 없다(손패에서 뺀 상태).
            var moves = new List<PileMove>();
            int drawCountAtSubmit = drawPile.Count;
            int discardCountAtSubmit = discardPile.Count;

            // 제출 직전의 값은 제출 효과나 손패 교체가 바꾸지 못한다.
            var played = preview.Card;
            var cycle = played.Definition.Cycle;
            var submission = new CardSubmission(played, PreservedCount());
            var previousManpower = EnemyManpower;
            int draft = played.Definition.DraftNumber;
            bool trial = draft != 0 || played.Definition.DraftName != null;
            activeDraft = trial ? new DraftRoll
            {
                Retentions = submission.Retentions, Remaining = submission.Remaining,
                DiscardCount = played.DiscardCount, Count = played.Definition.DiceCount
            } : null;
            hand.RemoveAt(handIndex);
            played.Preservation = played.Retentions = 0;
            ApplyDraft(DraftStep.Submit, draft);
            if (cycle.PreserveOnSubmit > 0)
                GrantPreservation(cycle.PreserveOnSubmit, cycle.RandomTargets, cycle.SubmitPreservedOnly, false);
            int discardBeforeHand = discardPile.Count;
            for (int i = 0; i < hand.Count;)
            {
                var card = hand[i];
                if (card.Preservation > 0)
                {
                    card.Preservation--;
                    card.Retentions++;
                    i++;
                    continue;
                }
                hand.RemoveAt(i);
                card.Retentions = 0;
                card.DiscardCount++;
                discardPile.Add(card);
                moves.Add(new PileMove(PileMoveKind.HandDiscarded, card, 1, drawPile.Count, discardPile.Count));
            }
            // 모든 버림이 끝난 다음, 이번에 버린 카드만 왼쪽부터 발동한다.
            List<int> echoes = null;
            for (int i = discardBeforeHand; i < discardPile.Count; i++)
            {
                var card = discardPile[i];
                var echo = card.Definition.Cycle;
                if (!echo.HasEcho) continue;
                (echoes ??= new List<int>()).Add(card.InstanceId);
                if (card.Definition.DraftNumber != 0)
                {
                    activeDraft ??= new DraftRoll { Count = played.Definition.DiceCount };
                    ApplyDraft(DraftStep.Echo,card.Definition.DraftNumber);
                }
                if (echo.EchoPreserve > 0) GrantPreservation(echo.EchoPreserve, 1, false, echo.EchoOnlyEmpty);
                if (Momentum <= echo.EchoMomentumMax) GainMomentum(echo.EchoMomentum);
                if (!echo.EchoOnlyEmpty || Warmup == 0) Warmup += echo.EchoWarmup;
            }
            recording = moves;
            while (hand.Count < handSize)
            {
                if (!DrawOne())
                    break;
            }

            // 신규 카드는 제출·잔향 때부터 누적한 상태를 사용한다. 기존 카드 전용 평가기는 비교 실험에 유지한다.
            // 피해는 즉시 EnemyBlock → 인력으로 들어가고 보스 단계 전환은 인력이 줄 때마다 확인한다(T71).
            // 적 카운트는 카드가 끝날 때 한 번 줄인다.
            int appliedWarmup = Warmup;
            Warmup = 0;
            if (cycle.ReinforcePreserved > 0) GrantPreservation(cycle.ReinforcePreserved, 0, true, false);
            var side = new PlayerSide(this, RemainingRerollStacks > 0 ? new List<DieReroll>() : null,
                cycle, submission, appliedWarmup);
            var evaluation = trial
                ? ResolveDraft(played.Definition, side, appliedWarmup, previousManpower)
                : CardEvaluator.Resolve(played.Definition, side);
            echoTarget = -1;
            preservationTargets = Array.Empty<int>();
            var destination = PileMoveKind.PlayedDiscarded;
            if (cycle.Exhaust)
            {
                exhausted.Add(played);
                destination = PileMoveKind.PlayedExhausted;
            }
            else if (cycle.ReturnToDraw)
            {
                var returned = drawPile.ToList();
                returned.Add(played);
                Shuffle(returned);
                drawPile.Clear();
                foreach (var card in returned) drawPile.Enqueue(card);
                destination = PileMoveKind.PlayedReturned;
            }
            else discardPile.Add(played);
            moves.Add(new PileMove(destination, played, 1, drawPile.Count, discardPile.Count));
            recording = null;
            if (enemyDeck != null)
            {
                enemyDeck.CountDown();
                RemainingEnemyCount = enemyDeck.RemainingCount;
            }
            else
            {
                RemainingEnemyCount--;
            }

            var result = NewResult(preview.Card, evaluation);
            result.PaidCost = preview.Cost;
            result.Submission = submission;
            result.AppliedWarmup = appliedWarmup;
            if (echoes != null) result.EchoInstanceIds = echoes.AsReadOnly();
            result.DrawCountAtSubmit = drawCountAtSubmit;
            result.DiscardCountAtSubmit = discardCountAtSubmit;
            result.PileMoves = Array.AsReadOnly(moves.ToArray());
            result.Rerolls = side.Rerolls?.AsReadOnly() ?? (IReadOnlyList<DieReroll>)Array.Empty<DieReroll>();
            result.PhaseTransition = activeDraft?.Transition ?? side.PhaseTransition;
            activeDraft = null;
            if (EnemyManpower <= 0)
            {
                // 오버킬 = 카드의 막히지 않은 피해 합 > 카드 시작 때 인력(막힌 피해는 세지 않는다). 승리 보상식은 그대로다.
                DidOverkill = evaluation.Unblocked > previousManpower;
                VictoryReward = GrantsVictoryReward
                    ? balance.Rules.VictoryReward(Enemy.Manpower, previousManpower, evaluation.Unblocked, LeverageTenths)
                    : BigInteger.Zero;
                PlayerHealth += VictoryReward;
                Status = BattleStatus.Won;
            }
            else if (RemainingEnemyCount == 0)
            {
                DoEnemyAttack(result);
            }

            Finish(result);
            return result;
        }

        public BattleActionResult Pass()
        {
            EnsureOngoing();
            // A-005 6: 패스는 손패·더미를 바꾸지 않는다(적 행동만 한다).
            PendingPreservation = 0;
            preservationTargets = Array.Empty<int>();
            echoTarget = -1;
            enemyDeck?.Pass();
            var result = NewResult(null, EmptyEvaluation(null));
            result.DrawCountAtSubmit = drawPile.Count;
            result.DiscardCountAtSubmit = discardPile.Count;
            DoEnemyAttack(result);
            Finish(result);
            return result;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// DEBUG(임시, 사용자 지시 2026-12-16): 지금 전투를 즉시 승리로 끝낸다. 진행 중일 때만, 남은 인력만큼 한 번 맞은 것처럼
        /// 정상 승리 계산을 그대로 탄다(오버킬 없음, EnemyBlock은 무시하고 인력을 0으로, 승리 보상은 GrantsVictoryReward·레버리지 규칙 그대로,
        /// 보상을 체력에 더함). 카드 제출 수·받은 피해는 바뀌지 않는다. 승리했으면 true.
        /// </summary>
        public bool DebugWin()
        {
            if (Status != BattleStatus.Ongoing || EnemyManpower <= 0)
                return false;

            BigInteger previousManpower = EnemyManpower;
            EnemyManpower = BigInteger.Zero;
            DidOverkill = false;
            VictoryReward = GrantsVictoryReward
                ? balance.Rules.VictoryReward(Enemy.Manpower, previousManpower, previousManpower, LeverageTenths)
                : BigInteger.Zero;
            PlayerHealth += VictoryReward;
            Status = BattleStatus.Won;
            return true;
        }

        /// <summary>DEBUG(임시, 사용자 지시 2026-12-16): 전투 안 체력을 value(양수)로 바꾼다. 이미 죽은 전투는 그대로 둔다.</summary>
        public void DebugSetHealth(BigInteger value)
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (Status != BattleStatus.Dead)
                PlayerHealth = value;
        }
#endif

        private BattleActionResult NewResult(BattleCard card, CardEvaluation evaluation) =>
            new BattleActionResult { Card = card, Evaluation = evaluation };

        private void Finish(BattleActionResult result)
        {
            result.VictoryReward = VictoryReward;
            result.DidOverkill = DidOverkill;
            result.Status = Status;
            result.PlayerBlockAfter = PlayerBlock;
            result.EnemyBlockAfter = EnemyBlock;
        }

        private CardEvaluation EmptyEvaluation(CardDefinition card) =>
            new CardEvaluation(card, new List<CardRecord>(), BigInteger.Zero, BigInteger.Zero, BigInteger.Zero, true,
                BigInteger.Zero, BigInteger.Zero, PlayerBlock, EnemyBlock, false);

        /// <summary>
        /// 적 행동(T91·T99, 6-2): 적 방어도를 0으로 둔 뒤 타격 합 S를 정하고, 피해 = ceil(S × L)을 PlayerBlock이 먼저 막고
        /// 나머지가 체력을 깎는다. 그 뒤 PlayerBlock = 0. 적 덱이면 적 카드들이 S와 적 방어도를 만들고, 공격 주사위 적은 S만 만든다.
        /// </summary>
        // A-005 5: 적 턴(적 덱 포함)은 플레이어 손패·더미를 건드리지 않는다. 호출 뒤 손패·더미 = 플레이어 쪽 최종 상태.
        private void DoEnemyAttack(BattleActionResult result)
        {
            Self.End();
            Self.Bleed = 0;
            Foe.Bleed += Foe.Wound;
            Foe.Normalize();
            BigInteger beforeTurn = EnemyManpower;
            EnemyBlock = BigInteger.Zero;
            BigInteger playerBlock = PlayerBlock;
            BigInteger hitTotal;
            BigInteger damage;
            BigInteger blocked;
            if (enemyDeck != null)
            {
                // N40·T91: 예고된 카드를 차례로 내고, 턴 타격 합 S에 레버리지를 한 번 곱해 올림한다(카드마다 올림하지 않음).
                var turn = enemyDeck.TakeTurn(playerBlock, hits => balance.Rules.ScaleEnemyAttack(hits, LeverageTenths), this);
                EnemyBlock = turn.EnemyBlockAfter;
                result.EnemyTurn = turn;
                result.EnemyAttackRolls = Array.AsReadOnly(turn.Plays.SelectMany(play => play.Rolls).ToArray());
                result.EnemyBlockGained = turn.BlockGained;
                hitTotal = turn.HitTotal;
                damage = turn.Damage;
                blocked = turn.BlockedByPlayer;
            }
            else
            {
                hitTotal = RollEnemyAttack(result);
                damage = balance.Rules.ScaleEnemyAttack(hitTotal, LeverageTenths);
                blocked = BigInteger.Min(playerBlock, damage);
            }

            BigInteger healthLost = damage - blocked;
            PlayerHealth -= healthLost;
            IncomingDamage += healthLost;
            PlayerBlock = BigInteger.Min(Self.Barrier, playerBlock - blocked);
            Self.Barrier = Self.Counter = 0;
            Foe.End();
            Foe.Bleed = 0;
            Self.Bleed = Self.Wound;
            RemainingEnemyCount = enemyDeck?.RemainingCount ?? CurrentCardsPerAction;
            if (PlayerHealth <= 0)
                Status = BattleStatus.Dead;

            if (PlayerHealth > 0 && EnemyManpower <= 0)
            {
                DidOverkill = EnemyManpower < 0;
                VictoryReward = GrantsVictoryReward
                    ? balance.Rules.VictoryReward(Enemy.Manpower, beforeTurn, beforeTurn - EnemyManpower, LeverageTenths)
                    : BigInteger.Zero;
                PlayerHealth += VictoryReward;
                Status = BattleStatus.Won;
            }
            else if (result.PhaseTransition == null) result.PhaseTransition = CheckBossPhase();
            result.EnemyAttacked = true;
            result.EnemyHitTotal = hitTotal;
            result.EnemyDamage = damage;
            result.EnemyBlockedByPlayer = blocked;
            result.EnemyHealthLost = healthLost;
        }

        private BigInteger RollPlayerDie(int zeroBasedIndex, List<DieReroll> rerolls)
        {
            var die = dice[zeroBasedIndex];
            BigInteger initial = die.Roll(random);
            if (RemainingRerollStacks == 0 || initial != die[0])
                return initial;

            int before = RemainingRerollStacks--;
            BigInteger final = die.Roll(random);
            rerolls.Add(new DieReroll(zeroBasedIndex + 1, initial, final, before, RemainingRerollStacks));
            return final;
        }

        private BossPhaseTransition CheckBossPhase()
        {
            var phase = Enemy.BossPhase;
            if (phase == null || IsBossPhaseActive || EnemyManpower <= 0 ||
                EnemyManpower * 100 > (BigInteger)Enemy.Manpower * phase.HealthThresholdPercent)
                return null;

            int previousRemainingCount = RemainingEnemyCount;
            if (enemyDeck != null)
            {
                // 적 덱 행은 전환 효과를 덱 행 상수로 낸다(연속 제출 +n은 다음 예고부터, 리필 교체는 남은 카운트 축소).
                enemyDeck.ApplyPhase();
                RemainingEnemyCount = enemyDeck.RemainingCount;
            }
            else
            {
                RemainingEnemyCount = Math.Min(previousRemainingCount, phase.CardsPerAction);
            }
            IsBossPhaseActive = true;
            return new BossPhaseTransition(Enemy, phase, previousRemainingCount, RemainingEnemyCount);
        }

        /// <summary>
        /// 한 장 뽑는다: 남은 드로우 더미를 먼저, 비면 그때 버린 더미를 섞어 이어서(DRAW_RULE_SOURCE 4절).
        /// 두 더미가 모두 비면 예외 없이 false를 돌려주고 멈춘다(덱이 작아 손패가 모자랄 수 있다).
        /// </summary>
        private bool DrawOne()
        {
            if (drawPile.Count == 0)
            {
                if (discardPile.Count == 0)
                    return false;

                // 실제로 섞은 때만 Reshuffled를 기록한다(Count = 섞어 드로우 더미로 옮긴 장수). 두 더미가 다 비어 멈출 때는 기록이 없다.
                int shuffled = discardPile.Count;
                Shuffle(discardPile);
                foreach (var card in discardPile)
                    drawPile.Enqueue(card);
                discardPile.Clear();
                recording?.Add(new PileMove(PileMoveKind.Reshuffled, null, shuffled, drawPile.Count, discardPile.Count));
            }

            var drawn = drawPile.Dequeue();
            drawn.Preservation = drawn.Definition.Cycle.Settle;
            hand.Add(drawn);
            recording?.Add(new PileMove(PileMoveKind.Drawn, hand[hand.Count - 1], 1, drawPile.Count, discardPile.Count));
            return true;
        }

        /// <summary>전투 난수로 Fisher-Yates 섞기(뒤에서 앞으로, 매번 random.Next(index + 1)). 전투 시작 섞기와 버린 더미 재섞기가 같이 쓴다.</summary>
        private void Shuffle(List<BattleCard> cards)
        {
            for (int index = cards.Count - 1; index > 0; index--)
            {
                int swapIndex = random.Next(index + 1);
                var card = cards[index];
                cards[index] = cards[swapIndex];
                cards[swapIndex] = card;
            }
        }

        private void GainMomentum(int amount) => Momentum += Math.Min(20 - Momentum, amount);

        private int PreservedCount()
        {
            int count = 0;
            foreach (var card in hand) if (card.Preservation > 0) count++;
            return count;
        }

        private void GrantPreservation(int amount, int randomTargets, bool preservedOnly, bool emptyOnly)
        {
            var targets = hand.Where(c => (!preservedOnly || c.Preservation > 0) &&
                                           (!emptyOnly || c.Preservation == 0)).ToList();
            int count = randomTargets == 0 ? targets.Count : Math.Min(randomTargets, targets.Count);
            for (int i = 0; i < count; i++)
            {
                int pick = count == targets.Count ? i : random.Next(i, targets.Count);
                var card = targets[pick];
                targets[pick] = targets[i];
                card.Preservation += amount;
            }
        }

        private void EnsureOngoing()
        {
            if (Status != BattleStatus.Ongoing)
                throw new InvalidOperationException("The battle has already ended.");
        }

        /// <summary>
        /// 플레이어 편(<see cref="ICardSide"/>, t105-boundary 1절). 굴림은 플레이어 주사위 + 전투 난수(재굴림 스택 보상 포함, 평가기와 무관),
        /// 면은 그 주사위의 현재 6면, 자기 방어도는 PlayerBlock, 상대 방어도는 EnemyBlock. 피해는 EnemyBlock → 인력 순으로 즉시 들어가고
        /// 인력이 줄 때마다 보스 전환을 확인하며, 인력이 0 이하면 카드는 계속하지 않는다. 보스 강화(T7)는 기본 카드의 공·수 결과에 같은 값을 더한다.
        /// </summary>
        private sealed class PlayerSide : ICardSide, ICardCycleSide
        {
            private readonly BattleState battle;

            public List<DieReroll> Rerolls { get; }
            public BossPhaseTransition PhaseTransition { get; private set; }

            private readonly CardCycle cycle;
            private readonly CardSubmission submission;
            private readonly int warmup;

            public PlayerSide(BattleState battle, List<DieReroll> rerolls, CardCycle cycle, CardSubmission submission, int warmup)
            {
                this.battle = battle;
                Rerolls = rerolls;
                this.cycle = cycle;
                this.submission = submission;
                this.warmup = warmup;
            }

            public BigInteger ResultBonus(int slot)
            {
                BigInteger bonus = slot == cycle.SecondRetentionSlot ? (BigInteger)submission.Retentions * cycle.SecondPerRetention : 0;
                if (cycle.BonusSlot == 0 || cycle.BonusSlot == slot)
                {
                    bonus += (BigInteger)submission.Retentions * cycle.PerRetention + (BigInteger)submission.Remaining * cycle.PerRemaining;
                    if (cycle.PerPreserved != 0) bonus += battle.PreservedCount() * cycle.PerPreserved;
                    if (submission.Retentions >= cycle.RetainedThreshold) bonus += cycle.ThresholdBonus;
                    if (battle.Momentum >= cycle.MomentumThreshold) bonus += cycle.MomentumBonus;
                }
                return warmup + BigInteger.Min(bonus, cycle.BonusCap);
            }

            public void AfterResult(int slot)
            {
                if (cycle.BonusSlot != 0 && cycle.BonusSlot != slot) return;
                battle.GainMomentum(cycle.UseMomentum);
                battle.Warmup += cycle.UseWarmup;
            }

            public BigInteger OwnBlock
            {
                get => battle.PlayerBlock;
                set => battle.PlayerBlock = value;
            }

            public BigInteger OpponentBlock => battle.EnemyBlock;

            public BigInteger Roll(int die) => battle.RollPlayerDie(die - 1, Rerolls);

            public IReadOnlyList<BigInteger> Faces(int die) => battle.dice[die - 1].Faces;

            public int RandomInclusive(int min, int max) => min + battle.random.Next(max - min + 1);

            public CardDamageOutcome Damage(BigInteger amount)
            {
                if (battle.EnemyManpower <= 0)
                    return new CardDamageOutcome(BigInteger.Zero, BigInteger.Zero, false);

                BigInteger blocked = BigInteger.Min(battle.EnemyBlock, amount);
                battle.EnemyBlock -= blocked;
                BigInteger unblocked = amount - blocked;
                if (unblocked.Sign > 0)
                {
                    battle.EnemyManpower -= unblocked;
                    PhaseTransition ??= battle.CheckBossPhase();
                }

                return new CardDamageOutcome(blocked, unblocked, battle.EnemyManpower > 0);
            }

            public BigInteger BasicBonus(CardDieKind kind) => battle.baseCardFaceBonus;
        }
    }
}
