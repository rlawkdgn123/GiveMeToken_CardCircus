using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;

namespace Game.Core.Shop
{
    public sealed class ShopOffer
    {
        public int SlotIndex { get; }
        public ShopProduct Product { get; }
        public int? AssignedTargetIndex { get; }
        public bool IsSold { get; internal set; }
        public bool IsAvailable { get; internal set; } = true;

        internal ShopOffer(int slotIndex, ShopProduct product, int? assignedTargetIndex)
        {
            SlotIndex = slotIndex;
            Product = product;
            AssignedTargetIndex = assignedTargetIndex;
        }
    }

    public sealed class ShopPurchaseOption
    {
        public ShopOffer Offer { get; }
        public int TargetIndex { get; }
        public int? FaceIndex { get; }
        public BigInteger Cost { get; }
        public BigInteger ExpectedTotalChange { get; }
        internal SixSidedDie QuotedDie { get; }

        internal ShopPurchaseOption(ShopOffer offer, int targetIndex, int? faceIndex, BigInteger cost,
            SixSidedDie die)
        {
            Offer = offer;
            TargetIndex = targetIndex;
            FaceIndex = faceIndex;
            Cost = cost;
            QuotedDie = die;
            ExpectedTotalChange = DiceModification.ExpectedTotalChange(offer.Product.Id, die, faceIndex);
        }
    }

    public sealed class ShopPurchaseResult
    {
        public ShopPurchaseOption Option { get; }
        public BigInteger Cost => Option.Cost;
        public BigInteger RemainingBalance { get; }
        public bool Completed { get; }
        public SixSidedDie Before => Option.QuotedDie;
        public SixSidedDie After { get; }
        public BigInteger TotalChange => After.Total - Before.Total;

        internal ShopPurchaseResult(ShopPurchaseOption option, BigInteger remainingBalance, SixSidedDie after,
            bool completed = true)
        {
            Option = option;
            RemainingBalance = remainingBalance;
            After = after;
            Completed = completed;
        }
    }

    public sealed class ShopState
    {
        private readonly ShopSettings settings;
        private readonly Random random;
        private readonly Random cardRandom;
        private readonly bool chargeFatalPayments;
        private SixSidedDie[] dice;
        private ProductPool[] pools;
        private ShopOffer[] offers;
        private ShopCardOffer[] cardOffers;
        private int rerolls;
        private int cardRerolls;

        public int VisitNumber { get; }
        public int PhaseIndex { get; }
        public IReadOnlyList<SixSidedDie> Dice { get; private set; }
        public IReadOnlyList<ShopOffer> Offers { get; private set; }
        public IReadOnlyList<ShopCardOffer> CardOffers { get; private set; }
        public BigInteger NextRerollCost => new BigInteger(settings.RerollPriceStep) << rerolls;
        // 카드 리롤 단가 미확정. 개조와 같은 설정 단가를 쓰되 횟수는 따로 센다.
        public BigInteger? NextCardRerollCost => cardOffers.Length == 0
            ? (BigInteger?)null : new BigInteger(settings.RerollPriceStep) << cardRerolls;
        public BigInteger MinimumPurchaseCost => GetMinimumPurchaseCost(GetPools());

        public ShopState(ShopSettings settings, int visitNumber, IReadOnlyList<SixSidedDie> dice, Random random,
            Random cardRandom = null, bool chargeFatalPayments = false)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            this.cardRandom = cardRandom ?? this.random;
            this.chargeFatalPayments = chargeFatalPayments;
            if (dice == null || dice.Count != 4 || dice.Any(die => die == null))
                throw new ArgumentException("A shop needs the four dice in their fixed order.", nameof(dice));

            VisitNumber = visitNumber;
            PhaseIndex = settings.GetPhaseIndex(visitNumber);
            this.dice = dice.ToArray();
            Dice = Array.AsReadOnly(this.dice);

            var marketPools = GetPools();
            if (!HasStockForEverySlot(marketPools))
                throw new ArgumentException("These settings have no eligible product for at least one slot target.",
                    nameof(settings));

            SetOffers(GenerateOffers(marketPools), GenerateCardOffers());
        }

        public IReadOnlyList<ShopPurchaseOption> GetPurchaseOptions()
        {
            var options = new List<ShopPurchaseOption>();
            foreach (var offer in offers)
            {
                if (!offer.IsAvailable)
                    continue;

                var cost = GetProductCost(offer.Product, !offer.AssignedTargetIndex.HasValue);
                int firstTarget = offer.AssignedTargetIndex ?? 0;
                int lastTarget = offer.AssignedTargetIndex ?? (dice.Length - 1);
                for (int target = firstTarget; target <= lastTarget; target++)
                {
                    var die = dice[target];
                    if (!DiceModification.RequiresFaceSelection(offer.Product.Id))
                    {
                        if (DiceModification.IsEligible(offer.Product.Id, die))
                            options.Add(new ShopPurchaseOption(offer, target, null, cost, die));
                        continue;
                    }

                    for (int face = 0; face < die.Faces.Count; face++)
                    {
                        if (DiceModification.IsEligible(offer.Product.Id, die, face))
                            options.Add(new ShopPurchaseOption(offer, target, face, cost, die));
                    }
                }
            }
            return options.AsReadOnly();
        }

        public HealthPaymentPreview? PreviewPurchase(ShopPurchaseOption option, BigInteger balance) =>
            balance > 0 && IsCurrentOption(option)
                ? new HealthPaymentPreview(balance, option.Cost)
                : (HealthPaymentPreview?)null;

        public HealthPaymentPreview? PreviewCardPurchase(ShopCardOffer offer, BigInteger balance) =>
            balance > 0 && IsCurrentCardOffer(offer)
                ? new HealthPaymentPreview(balance, offer.Cost.Value)
                : (HealthPaymentPreview?)null;

        public HealthPaymentPreview? PreviewReroll(BigInteger balance) =>
            balance > 0 && HasStockForEverySlot(GetPools())
                ? new HealthPaymentPreview(balance, NextRerollCost)
                : (HealthPaymentPreview?)null;

        public bool TryPurchase(ShopPurchaseOption option, BigInteger balance, out ShopPurchaseResult result)
        {
            result = null;
            if (!IsCurrentOption(option) || !TryGetPayment(balance, option.Cost, out var payment))
                return false;

            if (chargeFatalPayments && payment.WouldBeFatal)
            {
                result = new ShopPurchaseResult(option, payment.HealthAfterPayment, option.QuotedDie, completed: false);
                return true;
            }

            var offer = option.Offer;
            if (!DiceModification.TryApply(offer.Product.Id, option.QuotedDie, option.FaceIndex, random, out var after))
                return false;

            var updatedDice = (SixSidedDie[])dice.Clone();
            updatedDice[option.TargetIndex] = after;
            dice = updatedDice;
            Dice = Array.AsReadOnly(dice);
            pools = null;
            offer.IsSold = true;
            offer.IsAvailable = false;

            foreach (var remainingOffer in offers)
            {
                if (remainingOffer.IsAvailable && !HasEligibleTarget(remainingOffer))
                    remainingOffer.IsAvailable = false;
            }

            result = new ShopPurchaseResult(option, payment.HealthAfterPayment, after);
            return true;
        }

        public HealthPaymentPreview? PreviewCardReroll(BigInteger balance) =>
            balance > 0 && NextCardRerollCost is BigInteger cost
                ? new HealthPaymentPreview(balance, cost)
                : (HealthPaymentPreview?)null;

        public bool TryCardReroll(BigInteger balance, out BigInteger remainingBalance)
        {
            remainingBalance = balance;
            if (!(NextCardRerollCost is BigInteger cost) || !TryGetPayment(balance, cost, out var payment))
                return false;

            remainingBalance = payment.HealthAfterPayment;
            if (chargeFatalPayments && payment.WouldBeFatal) return true;

            var replacement = GenerateCardOffers();
            foreach (var oldOffer in cardOffers)
                oldOffer.IsAvailable = false;
            cardOffers = replacement;
            CardOffers = Array.AsReadOnly(cardOffers);
            cardRerolls++;
            return true;
        }

        public bool TryReroll(BigInteger balance, out BigInteger remainingBalance)
        {
            remainingBalance = balance;
            if (!TryGetPayment(balance, NextRerollCost, out var payment))
                return false;

            var marketPools = GetPools();
            if (!HasStockForEverySlot(marketPools))
                return false;

            if (chargeFatalPayments && payment.WouldBeFatal)
            {
                remainingBalance = payment.HealthAfterPayment;
                return true;
            }

            var replacement = GenerateOffers(marketPools);
            foreach (var oldOffer in offers)
                oldOffer.IsAvailable = false;
            offers = replacement;
            Offers = Array.AsReadOnly(offers);
            rerolls++;
            remainingBalance = payment.HealthAfterPayment;
            return true;
        }

        public bool TryPurchaseCard(ShopCardOffer offer, BigInteger balance, out ShopCardPurchaseResult result)
        {
            result = null;
            if (!IsCurrentCardOffer(offer) || !TryGetPayment(balance, offer.Cost.Value, out var payment))
                return false;

            int cost = offer.Cost.Value;
            bool completed = !chargeFatalPayments || !payment.WouldBeFatal;
            result = new ShopCardPurchaseResult(offer, cost, payment.HealthAfterPayment, completed);
            if (!completed)
                return true;

            offer.IsSold = true;
            offer.IsAvailable = false;
            return true;
        }

        /// <summary>이번 방문에서 카드 제거를 이미 결제했는지(T76 방문당 1회). 리롤과 무관하다.</summary>
        public bool CardRemovalUsed { get; private set; }

        /// <summary>
        /// 카드 제거 칸의 가격과 사용 가능 여부(T76). completedRemovals는 이번 판에 이미 제거한 횟수, deckSize는 현재 덱 장수.
        /// </summary>
        public CardRemovalQuote QuoteCardRemoval(int completedRemovals, int deckSize)
        {
            var removal = settings.CardRemoval;
            if (removal == null)
                return new CardRemovalQuote(null, CardRemovalBlock.NotOffered);

            var price = removal.PriceAfter(completedRemovals);
            if (CardRemovalUsed)
                return new CardRemovalQuote(price, CardRemovalBlock.UsedThisVisit);
            if (deckSize <= removal.MinimumDeckSize)
                return new CardRemovalQuote(price, CardRemovalBlock.DeckAtMinimum);
            return new CardRemovalQuote(price, CardRemovalBlock.None);
        }

        public HealthPaymentPreview? PreviewCardRemoval(int completedRemovals, int deckSize, BigInteger balance)
        {
            var quote = QuoteCardRemoval(completedRemovals, deckSize);
            return balance > 0 && quote.IsAvailable
                ? new HealthPaymentPreview(balance, quote.Price.Value)
                : (HealthPaymentPreview?)null;
        }

        /// <summary>
        /// 카드 제거 값을 결제한다(T56 결제 규칙: 치명 결제 허용 설정이면 결제 후 0 이하도 받는다). 성공하면 이번 방문은 사용 완료.
        /// 덱에서 카드를 빼는 일은 덱을 가진 쪽(RunState)이 한다.
        /// </summary>
        public bool TryPayCardRemoval(int completedRemovals, int deckSize, BigInteger balance, out HealthPaymentPreview payment)
        {
            payment = default;
            var quote = QuoteCardRemoval(completedRemovals, deckSize);
            if (!quote.IsAvailable || !TryGetPayment(balance, quote.Price.Value, out payment))
                return false;

            CardRemovalUsed = true;
            return true;
        }

        private bool TryGetPayment(BigInteger balance, BigInteger cost, out HealthPaymentPreview payment)
        {
            payment = new HealthPaymentPreview(balance, cost);
            return chargeFatalPayments ? balance > 0 : payment.HealthAfterPayment >= 0;
        }

        private bool IsCurrentOffer(ShopOffer offer) =>
            offer != null && offer.IsAvailable && offer.SlotIndex < offers.Length
                && ReferenceEquals(offers[offer.SlotIndex], offer);

        private bool IsCurrentOption(ShopPurchaseOption option) =>
            option != null && IsCurrentOffer(option.Offer) && ReferenceEquals(dice[option.TargetIndex], option.QuotedDie);

        private bool IsCurrentCardOffer(ShopCardOffer offer) =>
            offer != null && offer.IsAvailable && offer.Cost.HasValue && offer.SlotIndex < cardOffers.Length
                && ReferenceEquals(cardOffers[offer.SlotIndex], offer);

        private bool HasEligibleTarget(ShopOffer offer)
        {
            if (offer.AssignedTargetIndex is int target)
                return DiceModification.IsEligible(offer.Product.Id, dice[target]);

            return Array.Exists(dice, die => DiceModification.IsEligible(offer.Product.Id, die));
        }

        private void SetOffers(ShopOffer[] replacement, ShopCardOffer[] cardReplacement)
        {
            offers = replacement;
            Offers = Array.AsReadOnly(offers);
            cardOffers = cardReplacement;
            CardOffers = Array.AsReadOnly(cardOffers);
        }

        private BigInteger GetProductCost(ShopProduct product, bool chooseTarget)
        {
            BigInteger cost = settings.BasePrice(product.Tier);
            if (chooseTarget)
                cost += settings.DieChoiceSurcharge;
            if (DiceModification.RequiresFaceSelection(product.Id))
                cost += settings.FaceChoiceSurcharge;
            return cost;
        }

        private ProductPool[] GetPools()
        {
            if (pools != null)
                return pools;

            // The last pool belongs to the slot whose target can be chosen by the player.
            var marketPools = new ProductPool[dice.Length + 1];
            for (int index = 0; index < marketPools.Length; index++)
                marketPools[index] = new ProductPool(settings, PhaseIndex);

            foreach (var product in settings.Products)
            {
                if (!marketPools[dice.Length].AllowsTier(product.Tier))
                    continue;

                bool hasTarget = false;
                for (int target = 0; target < dice.Length; target++)
                {
                    if (DiceModification.IsEligible(product.Id, dice[target]))
                    {
                        marketPools[target].Add(product);
                        hasTarget = true;
                    }
                }

                if (hasTarget)
                    marketPools[dice.Length].Add(product);
            }

            pools = marketPools;
            return pools;
        }

        private bool HasStockForEverySlot(ProductPool[] marketPools)
        {
            if (settings.FixedTargetSlots > 0)
            {
                for (int index = 0; index < dice.Length; index++)
                {
                    if (!marketPools[index].HasProducts)
                        return false;
                }
            }

            return settings.ChoiceTargetSlots == 0 || marketPools[dice.Length].HasProducts;
        }

        private BigInteger GetMinimumPurchaseCost(ProductPool[] marketPools)
        {
            BigInteger? cheapest = null;
            for (int index = 0; index < marketPools.Length; index++)
            {
                bool choice = index == dice.Length;
                if (choice ? settings.ChoiceTargetSlots == 0 : settings.FixedTargetSlots == 0)
                    continue;

                foreach (var product in marketPools[index].Products)
                {
                    var cost = GetProductCost(product, choice);
                    if (!cheapest.HasValue || cost < cheapest.Value)
                        cheapest = cost;
                }
            }
            return cheapest ?? BigInteger.Zero;
        }

        private ShopOffer[] GenerateOffers(ProductPool[] marketPools)
        {
            var selections = new (ShopProduct product, int? target)[settings.SlotCount];
            for (int slot = 0; slot < selections.Length; slot++)
            {
                int? target = slot < settings.FixedTargetSlots ? random.Next(dice.Length) : (int?)null;
                selections[slot] = (marketPools[target ?? dice.Length].Draw(random), target);
            }

            for (int slot = selections.Length - 1; slot > 0; slot--)
            {
                int other = random.Next(slot + 1);
                (selections[slot], selections[other]) = (selections[other], selections[slot]);
            }

            var result = new ShopOffer[selections.Length];
            for (int slot = 0; slot < selections.Length; slot++)
                result[slot] = new ShopOffer(slot, selections[slot].product, selections[slot].target);

            return result;
        }

        private ShopCardOffer[] GenerateCardOffers()
        {
            var cards = settings.Cards;
            if (cards == null || cards.SlotCount == 0)
                return Array.Empty<ShopCardOffer>();

            var result = new ShopCardOffer[cards.SlotCount];
            for (int slot = 0; slot < result.Length; slot++)
            {
                var product = cards.Draw(cardRandom);
                result[slot] = new ShopCardOffer(slot, product, product?.Card.Price);
            }
            return result;
        }

        private sealed class ProductPool
        {
            private readonly ShopSettings settings;
            private readonly int phaseIndex;
            private readonly List<ShopProduct>[] products = new List<ShopProduct>[ShopSettings.TierCount];

            internal IEnumerable<ShopProduct> Products => products.SelectMany(tier => tier);
            internal bool HasProducts => Array.Exists(products, tier => tier.Count > 0);

            internal ProductPool(ShopSettings settings, int phaseIndex)
            {
                this.settings = settings;
                this.phaseIndex = phaseIndex;
                for (int tier = 0; tier < products.Length; tier++)
                    products[tier] = new List<ShopProduct>();
            }

            internal bool AllowsTier(ShopTier tier)
            {
                if (tier == ShopTier.Rare)
                    return settings.RareWeight > 0;
                if (tier == ShopTier.Special)
                    return settings.SpecialWeight > 0;

                return settings.CommonWeight > 0 && settings.CommonTierWeight(phaseIndex, (int)tier) > 0;
            }

            internal void Add(ShopProduct product) => products[(int)product.Tier].Add(product);

            internal ShopProduct Draw(Random random)
            {
                int lowWeight = WeightOf(ShopTier.Low, settings.CommonTierWeight(phaseIndex, (int)ShopTier.Low));
                int middleWeight = WeightOf(ShopTier.Medium, settings.CommonTierWeight(phaseIndex, (int)ShopTier.Medium));
                int highWeight = WeightOf(ShopTier.High, settings.CommonTierWeight(phaseIndex, (int)ShopTier.High));
                int commonTotal = lowWeight + middleWeight + highWeight;
                int commonWeight = commonTotal > 0 ? settings.CommonWeight : 0;
                int rareWeight = WeightOf(ShopTier.Rare, settings.RareWeight);
                int specialWeight = WeightOf(ShopTier.Special, settings.SpecialWeight);

                int rarityDraw = random.Next(commonWeight + rareWeight + specialWeight);
                if (rarityDraw >= commonWeight)
                    return DrawFromTier(rarityDraw - commonWeight < rareWeight ? ShopTier.Rare : ShopTier.Special, random);

                int commonDraw = random.Next(commonTotal);
                if (commonDraw < lowWeight)
                    return DrawFromTier(ShopTier.Low, random);

                return DrawFromTier(commonDraw - lowWeight < middleWeight ? ShopTier.Medium : ShopTier.High, random);
            }

            private int WeightOf(ShopTier tier, int weight) => products[(int)tier].Count > 0 ? weight : 0;

            private ShopProduct DrawFromTier(ShopTier tier, Random random)
            {
                var candidates = products[(int)tier];
                return candidates[random.Next(candidates.Count)];
            }
        }
    }
}
