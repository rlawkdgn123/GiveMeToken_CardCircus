using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;

namespace Game.App.Runs
{
    public sealed class RunState
    {
        private readonly CombatData balance;
        private readonly List<CardDefinition> deck;
        private IReadOnlyList<SixSidedDie> dice;
        private BigInteger health;
        private ShopState shop;

        public IReadOnlyList<CardDefinition> Deck { get; }
        public IReadOnlyList<SixSidedDie> Dice => shop?.Dice ?? dice;
        public BigInteger Health => Battle?.PlayerHealth ?? health;
        public BattleState Battle { get; private set; }
        public IReadOnlyList<ShopOffer> ModificationOffers => shop?.Offers ?? Array.Empty<ShopOffer>();
        public IReadOnlyList<ShopCardOffer> CardOffers => shop?.CardOffers ?? Array.Empty<ShopCardOffer>();
        public BigInteger? NextRerollCost => shop?.NextRerollCost;
        public BigInteger? NextCardRerollCost => shop?.NextCardRerollCost;

        public RunState(CombatData balance, IReadOnlyList<SixSidedDie> startingDice)
        {
            this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
            if (startingDice == null || startingDice.Count != CardEvaluator.DiceCount || startingDice.Any(die => die == null))
                throw new ArgumentException("A run requires four dice in fixed order.", nameof(startingDice));

            dice = Array.AsReadOnly(startingDice.ToArray());
            health = balance.Rules.StartingHealth;
            deck = new List<CardDefinition>(balance.CreateStartingDeck());
            Deck = deck.AsReadOnly();
        }

        public BattleState StartBattle(EnemyDefinition enemy, Random random, int leverageTenths,
            BigInteger baseCardFaceBonus = default, int startingRerollStacks = 0, bool grantsVictoryReward = true,
            Func<string, CardDefinition> enemyCards = null)
        {
            if (Health <= 0)
                throw new InvalidOperationException("A dead run cannot start another battle.");
            if (Battle?.Status == BattleStatus.Ongoing)
                throw new InvalidOperationException("The current battle has not ended.");
            if (Battle?.Status == BattleStatus.Won && Battle.Enemy.Tier != EnemyTier.Boss)
                throw new InvalidOperationException("Open the shop after a general or elite victory before starting another battle.");

            var nextDice = Dice;
            var nextBattle = BattleState.Start(balance, enemy, nextDice, random, leverageTenths, Health,
                baseCardFaceBonus, deck, startingRerollStacks, grantsVictoryReward, enemyCards);
            dice = nextDice;
            shop = null;
            Battle = nextBattle;
            return nextBattle;
        }

        public void OpenShop(ShopSettings settings, int visitNumber, Random random, Random cardRandom = null)
        {
            if (Battle?.Status != BattleStatus.Won || Battle.Enemy.Tier == EnemyTier.Boss)
                throw new InvalidOperationException("A shop opens once after a general or elite victory.");

            var nextShop = new ShopState(settings, visitNumber, dice, random, cardRandom, chargeFatalPayments: true);
            health = Battle.PlayerHealth;
            Battle = null;
            shop = nextShop;
        }

        public bool TryPurchaseCard(ShopCardOffer offer, out ShopCardPurchaseResult result)
        {
            result = null;
            if (shop == null || health <= 0 || !shop.TryPurchaseCard(offer, health, out result))
                return false;

            health = result.RemainingBalance;
            if (result.Completed)
                deck.Add(result.Card);
            return true;
        }

        public HealthPaymentPreview? PreviewCardPurchase(ShopCardOffer offer) =>
            shop?.PreviewCardPurchase(offer, health);

        public HealthPaymentPreview? PreviewModificationPurchase(ShopPurchaseOption option) =>
            shop?.PreviewPurchase(option, health);

        public HealthPaymentPreview? PreviewReroll() => shop?.PreviewReroll(health);
        public HealthPaymentPreview? PreviewCardReroll() => shop?.PreviewCardReroll(health);

        /// <summary>이번 판에 완료한 카드 제거 횟수(T76 가격 누적 기준).</summary>
        public int CardRemovals { get; private set; }

        /// <summary>
        /// 열린 상점의 카드 제거 칸 가격·사용 가능 여부. 상점이 없으면 null. 덱에 제거할 수 있는 카드(<see cref="CardDefinition.Removable"/>)가
        /// 하나도 없으면 NoRemovableCard로 막힌다(T104).
        /// </summary>
        public CardRemovalQuote? CardRemovalQuote =>
            shop == null ? (CardRemovalQuote?)null : CardRemoval.WithDeck(shop.QuoteCardRemoval(CardRemovals, deck.Count), deck);

        public HealthPaymentPreview? PreviewCardRemoval()
        {
            var quote = CardRemovalQuote;
            return health > 0 && quote.HasValue && quote.Value.IsAvailable
                ? shop.PreviewCardRemoval(CardRemovals, deck.Count, health)
                : null;
        }

        /// <summary>
        /// 덱의 deckIndex 위치 카드를 제거한다(T76). 제거 불가 카드(기본 카드 등 Removable false)는 고를 수 없다(T104). 결제로 사망하면
        /// 체력만 빠지고 카드는 남는다(T56).
        /// </summary>
        public bool TryRemoveCard(int deckIndex, out CardRemovalResult result)
        {
            result = null;
            if (shop == null || health <= 0 || deckIndex < 0 || deckIndex >= deck.Count || !CardRemoval.IsRemovable(deck[deckIndex]))
                return false;

            var quote = CardRemoval.WithDeck(shop.QuoteCardRemoval(CardRemovals, deck.Count), deck);
            if (!quote.IsAvailable || !shop.TryPayCardRemoval(CardRemovals, deck.Count, health, out var payment))
                return false;

            health = payment.HealthAfterPayment;
            CardDefinition removed = null;
            bool completed = !payment.WouldBeFatal;
            if (completed)
            {
                removed = deck[deckIndex];
                deck.RemoveAt(deckIndex);
                CardRemovals++;
            }

            result = new CardRemovalResult(removed, deckIndex, quote.Price.Value, health, completed);
            return true;
        }

        public IReadOnlyList<ShopPurchaseOption> GetModificationOptions()
        {
            return shop == null || health <= 0 ? Array.Empty<ShopPurchaseOption>() : shop.GetPurchaseOptions();
        }

        public bool TryPurchaseModification(ShopPurchaseOption option, out ShopPurchaseResult result)
        {
            result = null;
            if (shop == null || health <= 0 || !shop.TryPurchase(option, health, out result))
                return false;

            health = result.RemainingBalance;
            return true;
        }

        public bool TryCardReroll(out BigInteger remainingHealth)
        {
            remainingHealth = Health;
            if (shop == null || health <= 0 || !shop.TryCardReroll(health, out remainingHealth))
                return false;
            health = remainingHealth;
            return true;
        }

        public bool TryReroll(out BigInteger remainingHealth)
        {
            remainingHealth = Health;
            if (shop == null || health <= 0 || !shop.TryReroll(health, out remainingHealth))
                return false;

            health = remainingHealth;
            return true;
        }

        internal void LeaveShop()
        {
            if (shop == null)
                throw new InvalidOperationException("There is no open shop.");
            dice = shop.Dice;
            shop = null;
        }

        internal void FinishBattleWithoutShop(BigInteger endingHealth)
        {
            if (Battle?.Status != BattleStatus.Won || endingHealth <= 0)
                throw new InvalidOperationException("Only a living victor can continue without a shop.");
            health = endingHealth;
            Battle = null;
        }

        internal bool TryPayEventCost(int cost)
        {
            if (cost < 0)
                throw new ArgumentOutOfRangeException(nameof(cost));
            var payment = PreviewEventCost(cost);
            if (!payment.HasValue)
                return false;
            health = payment.Value.HealthAfterPayment;
            return true;
        }

        internal HealthPaymentPreview? PreviewEventCost(int cost) =>
            Health > 0 ? new HealthPaymentPreview(Health, cost) : (HealthPaymentPreview?)null;

        internal void AddEventHealth(int amount) => health += amount;

        internal void AddEventCard(CardDefinition card) => deck.Add(card);

        internal void ReplaceEventDice(IReadOnlyList<SixSidedDie> updatedDice) => dice = updatedDice;
    }
}
