using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Dice;

namespace Game.Core.Combat
{
    public sealed class BattleState
    {
        private readonly CombatData balance;
        private readonly SixSidedDie[] dice;
        private readonly Random random;
        private readonly BigInteger baseCardFaceBonus;
        private readonly Queue<BattleCard> drawPile = new Queue<BattleCard>();
        private readonly List<BattleCard> hand = new List<BattleCard>();
        private readonly List<BattleCard> discardPile = new List<BattleCard>();
        private readonly EnemyDeckState enemyDeck;
        private EnemyTurnResult lastEnemyTurn;

        public EnemyDefinition Enemy { get; }
        public int LeverageTenths { get; }
        public BigInteger PlayerHealth { get; private set; }
        public BigInteger EnemyManpower { get; private set; }
        public int RemainingEnemyCount { get; private set; }
        public int CurrentCardsPerAction => IsBossPhaseActive ? Enemy.BossPhase.CardsPerAction : Enemy.CardsPerAction;
        public int CurrentAttackDiceCount => IsBossPhaseActive ? Enemy.BossPhase.AttackDiceCount : Enemy.AttackDiceCount;
        public int RemainingRerollStacks { get; private set; }
        public int CardsSubmitted { get; private set; }
        public BigInteger IncomingDamage { get; private set; }
        public BigInteger VictoryReward { get; private set; }

        /// <summary>
        /// 승리 때 일반 승리 보상을 체력에 더하는 전투인가. 이벤트 전투(T83, BOSS_EVENT_1 5-1)는 false라
        /// VictoryReward가 0이고 전투 안 체력에도 더하지 않는다(끝나면 진입 체력으로 복원).
        /// </summary>
        public bool GrantsVictoryReward { get; }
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
            bool grantsVictoryReward = true, Func<string, CardDefinition> enemyCards = null)
        {
            return new BattleState(balance, enemy, dice, random, leverageTenths, startingHealth, baseCardFaceBonus, deck,
                startingRerollStacks, grantsVictoryReward, enemyCards);
        }

        private BattleState(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth,
            BigInteger baseCardFaceBonus, IEnumerable<CardDefinition> deck, int startingRerollStacks,
            bool grantsVictoryReward, Func<string, CardDefinition> enemyCards)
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
            Hand = hand.AsReadOnly();
            DiscardPile = discardPile.AsReadOnly();
            foreach (var definition in deck ?? balance.CreateStartingDeck())
            {
                if (definition == null)
                    throw new ArgumentException("The deck contains an undefined card.", nameof(deck));
                var card = definition.Id == balance.BaseCard.Id ? balance.BaseCard : definition;
                drawPile.Enqueue(new BattleCard(drawPile.Count, card));
            }
            if (drawPile.Count < setup.OpeningHandCount)
                throw new ArgumentException("The deck does not contain enough cards for the opening hand.", nameof(deck));

            for (int drawn = 0; drawn < setup.OpeningHandCount; drawn++)
                DrawOne();

            // N40 적 덱: 플레이어 덱을 다 차린 뒤에 만든다(공격 주사위 적의 난수 흐름은 그대로).
            if (Enemy.Deck != null)
            {
                Func<string, CardDefinition> lookup = id => id == balance.BaseCard.Id ? balance.BaseCard : enemyCards?.Invoke(id);
                enemyDeck = new EnemyDeckState(Enemy.Deck.Build(lookup), this.random);
                RemainingEnemyCount = enemyDeck.RemainingCount;
            }
        }

        public CardPlayPreview PreviewCard(int handIndex)
        {
            EnsureOngoing();
            if (handIndex < 0 || handIndex >= hand.Count)
                throw new ArgumentOutOfRangeException(nameof(handIndex));

            var card = hand[handIndex];
            return new CardPlayPreview(card, PlayerHealth, card.Definition.HasEffect);
        }

        public BattleActionResult PlayCard(int handIndex)
        {
            var preview = PreviewCard(handIndex);
            if (!preview.HasSupportedEffect)
                throw new NotSupportedException($"Card '{preview.Card.Definition.Id}' has no implemented effect.");

            CardsSubmitted++;
            PlayerHealth = preview.HealthAfterPayment;
            if (PlayerHealth <= 0)
            {
                Status = BattleStatus.Dead;
                return new BattleActionResult(preview.Card, Array.Empty<BigInteger>(), 0, Array.Empty<BigInteger>(), 0, 0, Status);
            }

            // N33 누적 방식: 1~k번 주사위를 하나씩 굴려 타격마다 바로 적용하고, 적이 죽으면 남은 주사위는 굴리지 않는다.
            // 보스 단계 전환은 타격마다 확인하고(T71), 적 카운트는 카드가 끝날 때 한 번 줄인다.
            bool isBaseCard = ReferenceEquals(preview.Card.Definition, balance.BaseCard);
            var rerolls = RemainingRerollStacks > 0 ? new List<DieReroll>() : null;
            BigInteger previousManpower = EnemyManpower;
            BossPhaseTransition phaseTransition = null;
            var evaluation = CardEvaluator.Resolve(preview.Card.Definition, index => RollPlayerDie(index, rerolls),
                isBaseCard ? baseCardFaceBonus : BigInteger.Zero,
                hitDamage =>
                {
                    EnemyManpower -= hitDamage;
                    phaseTransition ??= CheckBossPhase();
                    return EnemyManpower > 0;
                });
            BigInteger damage = evaluation.Damage;
            hand.RemoveAt(handIndex);
            discardPile.Add(preview.Card);
            DrawOne();
            if (enemyDeck != null)
            {
                enemyDeck.CountDown();
                RemainingEnemyCount = enemyDeck.RemainingCount;
            }
            else
            {
                RemainingEnemyCount--;
            }

            IReadOnlyList<BigInteger> enemyRolls = Array.Empty<BigInteger>();
            BigInteger enemyDamage = BigInteger.Zero;
            lastEnemyTurn = null;
            if (EnemyManpower <= 0)
            {
                DidOverkill = damage > previousManpower;
                VictoryReward = GrantsVictoryReward
                    ? balance.Rules.VictoryReward(Enemy.Manpower, previousManpower, damage, LeverageTenths)
                    : BigInteger.Zero;
                PlayerHealth += VictoryReward;
                Status = BattleStatus.Won;
            }
            else if (RemainingEnemyCount == 0)
            {
                enemyDamage = DoEnemyAttack(out enemyRolls);
            }

            return new BattleActionResult(preview.Card, evaluation.RawRolls, damage, enemyRolls,
                enemyDamage, VictoryReward, Status, evaluation.AdjustedRolls, rerolls?.AsReadOnly(), phaseTransition, DidOverkill,
                evaluation.Hits, evaluation.StoppedEarly, lastEnemyTurn);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// DEBUG(임시, 사용자 지시 2026-12-16): 지금 전투를 즉시 승리로 끝낸다. 진행 중일 때만, 남은 인력만큼 한 번 맞은 것처럼
        /// 정상 승리 계산을 그대로 탄다(오버킬 없음, 승리 보상은 GrantsVictoryReward·레버리지 규칙 그대로, 보상을 체력에 더함).
        /// 카드 제출 수·받은 피해는 바뀌지 않는다. 승리했으면 true.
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

        public BattleActionResult Pass()
        {
            EnsureOngoing();
            enemyDeck?.Pass();
            BigInteger enemyDamage = DoEnemyAttack(out var enemyRolls);
            return new BattleActionResult(null, Array.Empty<BigInteger>(), 0, enemyRolls, enemyDamage, 0, Status,
                enemyTurn: lastEnemyTurn);
        }

        private BigInteger DoEnemyAttack(out IReadOnlyList<BigInteger> rolls)
        {
            BigInteger total;
            if (enemyDeck != null)
            {
                // N40·T91: 예고된 카드를 차례로 내고, 턴 타격 합 S에 레버리지를 한 번 곱해 올림한다(카드마다 올림하지 않음).
                lastEnemyTurn = enemyDeck.TakeTurn();
                rolls = Array.AsReadOnly(lastEnemyTurn.Plays.SelectMany(play => play.Rolls).ToArray());
                total = lastEnemyTurn.HitTotal;
            }
            else
            {
                lastEnemyTurn = null;
                total = Enemy.RollAttack(random, CurrentAttackDiceCount, out rolls);
            }

            BigInteger damage = balance.Rules.ScaleEnemyAttack(total, LeverageTenths);
            PlayerHealth -= damage;
            IncomingDamage += damage;
            RemainingEnemyCount = enemyDeck?.RemainingCount ?? CurrentCardsPerAction;
            if (PlayerHealth <= 0)
                Status = BattleStatus.Dead;

            return damage;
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

        private void DrawOne()
        {
            if (drawPile.Count == 0)
            {
                for (int index = discardPile.Count - 1; index > 0; index--)
                {
                    int swapIndex = random.Next(index + 1);
                    var card = discardPile[index];
                    discardPile[index] = discardPile[swapIndex];
                    discardPile[swapIndex] = card;
                }

                foreach (var card in discardPile)
                    drawPile.Enqueue(card);
                discardPile.Clear();
            }

            hand.Add(drawPile.Dequeue());
        }

        private void EnsureOngoing()
        {
            if (Status != BattleStatus.Ongoing)
                throw new InvalidOperationException("The battle has already ended.");
        }
    }
}
