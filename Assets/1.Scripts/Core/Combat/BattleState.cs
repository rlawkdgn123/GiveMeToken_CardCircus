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

        public static BattleState Start(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth = null,
            BigInteger baseCardFaceBonus = default, IEnumerable<CardDefinition> deck = null, int startingRerollStacks = 0,
            bool grantsVictoryReward = true)
        {
            return new BattleState(balance, enemy, dice, random, leverageTenths, startingHealth, baseCardFaceBonus, deck,
                startingRerollStacks, grantsVictoryReward);
        }

        private BattleState(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth,
            BigInteger baseCardFaceBonus, IEnumerable<CardDefinition> deck, int startingRerollStacks,
            bool grantsVictoryReward)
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
            RemainingEnemyCount--;

            IReadOnlyList<BigInteger> enemyRolls = Array.Empty<BigInteger>();
            BigInteger enemyDamage = BigInteger.Zero;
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
                evaluation.Hits, evaluation.StoppedEarly);
        }

        public BattleActionResult Pass()
        {
            EnsureOngoing();
            BigInteger enemyDamage = DoEnemyAttack(out var enemyRolls);
            return new BattleActionResult(null, Array.Empty<BigInteger>(), 0, enemyRolls, enemyDamage, 0, Status);
        }

        private BigInteger DoEnemyAttack(out IReadOnlyList<BigInteger> rolls)
        {
            BigInteger total = Enemy.RollAttack(random, CurrentAttackDiceCount, out rolls);
            BigInteger damage = balance.Rules.ScaleEnemyAttack(total, LeverageTenths);
            PlayerHealth -= damage;
            IncomingDamage += damage;
            RemainingEnemyCount = CurrentCardsPerAction;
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
            RemainingEnemyCount = Math.Min(previousRemainingCount, phase.CardsPerAction);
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
