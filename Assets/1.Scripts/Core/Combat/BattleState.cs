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
        public BattleStatus Status { get; private set; }
        public IReadOnlyList<BattleCard> Hand { get; }
        public IReadOnlyList<BattleCard> DiscardPile { get; }
        public int DrawCount => drawPile.Count;

        public static BattleState Start(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth = null,
            BigInteger baseCardFaceBonus = default, IEnumerable<CardDefinition> deck = null)
        {
            return new BattleState(balance, enemy, dice, random, leverageTenths, startingHealth, baseCardFaceBonus, deck);
        }

        private BattleState(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice,
            Random random, int leverageTenths, BigInteger? startingHealth,
            BigInteger baseCardFaceBonus, IEnumerable<CardDefinition> deck)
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

            LeverageTenths = leverageTenths;
            PlayerHealth = startingHealth ?? balance.Rules.StartingHealth;
            this.baseCardFaceBonus = baseCardFaceBonus;
            EnemyManpower = Enemy.Manpower;
            RemainingEnemyCount = Enemy.CardsPerAction;
            Hand = hand.AsReadOnly();
            DiscardPile = discardPile.AsReadOnly();
            foreach (var definition in deck ?? Enumerable.Repeat(balance.BaseCard, setup.StartingDeckCount))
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
            return new CardPlayPreview(card, PlayerHealth,
                ReferenceEquals(card.Definition, balance.BaseCard) || card.Definition.Damage != null);
        }

        public BattleActionResult PlayCard(int handIndex)
        {
            var preview = PreviewCard(handIndex);
            if (!preview.HasSupportedEffect)
                throw new NotSupportedException($"Card '{preview.Card.Definition.Id}' has no implemented effect.");

            PlayerHealth = preview.HealthAfterPayment;
            if (PlayerHealth <= 0)
            {
                Status = BattleStatus.Dead;
                return new BattleActionResult(preview.Card, Array.Empty<BigInteger>(), 0, false, 0, 0, Status);
            }

            bool isBaseCard = ReferenceEquals(preview.Card.Definition, balance.BaseCard);
            var evaluation = CardEvaluator.Evaluate(preview.Card.Definition, index => dice[index].Roll(random), isBaseCard);
            BigInteger damage = evaluation.Damage + (isBaseCard ? baseCardFaceBonus : BigInteger.Zero);
            BigInteger previousManpower = EnemyManpower;
            EnemyManpower -= damage;
            hand.RemoveAt(handIndex);
            discardPile.Add(preview.Card);
            DrawOne();
            RemainingEnemyCount--;

            BigInteger reward = BigInteger.Zero;
            bool enemyAttacked = false;
            BigInteger enemyDamage = BigInteger.Zero;
            if (EnemyManpower <= 0)
            {
                reward = balance.Rules.VictoryReward(Enemy.Manpower, previousManpower, damage, LeverageTenths);
                PlayerHealth += reward;
                Status = BattleStatus.Won;
            }
            else if (RemainingEnemyCount == 0)
            {
                enemyAttacked = true;
                enemyDamage = DoEnemyAttack();
            }

            return new BattleActionResult(preview.Card, evaluation.RawRolls, damage, enemyAttacked,
                enemyDamage, reward, Status, evaluation.AdjustedRolls);
        }

        public BattleActionResult Pass()
        {
            EnsureOngoing();
            BigInteger enemyDamage = DoEnemyAttack();
            return new BattleActionResult(null, Array.Empty<BigInteger>(), 0, true, enemyDamage, 0, Status);
        }

        private BigInteger DoEnemyAttack()
        {
            BigInteger damage = balance.Rules.ScaleEnemyAttack(Enemy.RollAttack(random), LeverageTenths);
            PlayerHealth -= damage;
            RemainingEnemyCount = Enemy.CardsPerAction;
            if (PlayerHealth <= 0)
                Status = BattleStatus.Dead;

            return damage;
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
