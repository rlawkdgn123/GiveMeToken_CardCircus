using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core.Shop
{
    public enum ShopTier
    {
        Low,
        Medium,
        High,
        Rare,
        Special
    }

    public sealed class ShopProduct
    {
        public int Id { get; }
        public ShopTier Tier { get; }

        public ShopProduct(int id, ShopTier tier)
        {
            Id = id;
            Tier = tier;
        }
    }

    public sealed class ShopSettings
    {
        private const int CommonTierCount = (int)ShopTier.High + 1;
        internal const int TierCount = (int)ShopTier.Special + 1;

        private readonly int[] tierPrices;
        private readonly int[] rarityWeights;
        private readonly int[][] phasePriceWeights;

        public int PhaseSize { get; }
        public int PhaseCount => phasePriceWeights.Length;
        public int VisitCount { get; }
        public int FixedTargetSlots { get; }
        public int ChoiceTargetSlots { get; }
        public int SlotCount { get; }
        public int TotalSlotCount { get; }
        public ShopCardSettings Cards { get; }

        /// <summary>카드 제거 서비스 칸(T76). null이면 이 상점 설정에는 카드 제거가 없다.</summary>
        public CardRemovalSettings CardRemoval { get; }
        public int RerollPriceStep { get; }
        public int DieChoiceSurcharge { get; }
        public int FaceChoiceSurcharge { get; }
        public IReadOnlyList<ShopProduct> Products { get; }

        public ShopSettings(int phaseSize, int fixedTargetSlots, int choiceTargetSlots, int rerollPriceStep,
            int dieChoiceSurcharge, int faceChoiceSurcharge, IEnumerable<ShopProduct> products,
            IReadOnlyList<int> tierPrices, IReadOnlyList<int> rarityWeights,
            IEnumerable<IReadOnlyList<int>> phasePriceWeights, ShopCardSettings cards = null, CardRemovalSettings cardRemoval = null)
        {
            if (phaseSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(phaseSize));
            if (fixedTargetSlots < 0 || choiceTargetSlots < 0 || fixedTargetSlots + (long)choiceTargetSlots <= 0)
                throw new ArgumentException("Configure at least one shop slot.");
            if (rerollPriceStep <= 0)
                throw new ArgumentOutOfRangeException(nameof(rerollPriceStep));
            if (dieChoiceSurcharge < 0 || faceChoiceSurcharge < 0)
                throw new ArgumentException("Choice surcharges cannot be negative.");

            if (products == null)
                throw new ArgumentNullException(nameof(products));
            var catalog = products.ToArray();
            if (catalog.Length == 0 || Array.Exists(catalog, product => product == null
                || product.Id < 1 || product.Id > 64 || (int)product.Tier < 0 || (int)product.Tier >= TierCount))
                throw new ArgumentException("The catalog must contain valid modification IDs and tiers.", nameof(products));
            if (catalog.Select(product => product.Id).Distinct().Count() != catalog.Length)
                throw new ArgumentException("Modification IDs must be unique in the catalog.", nameof(products));

            if (tierPrices == null || tierPrices.Count != TierCount || tierPrices.Any(price => price <= 0))
                throw new ArgumentException("Supply a positive price for each tier.", nameof(tierPrices));
            this.tierPrices = tierPrices.ToArray();
            this.rarityWeights = CopyWeights(rarityWeights, 3, nameof(rarityWeights));

            if (phasePriceWeights == null)
                throw new ArgumentNullException(nameof(phasePriceWeights));
            this.phasePriceWeights = phasePriceWeights.Select(weights =>
                CopyWeights(weights, CommonTierCount, nameof(phasePriceWeights))).ToArray();
            if (this.phasePriceWeights.Length == 0)
                throw new ArgumentException("Configure at least one shop phase.", nameof(phasePriceWeights));

            PhaseSize = phaseSize;
            VisitCount = checked(phaseSize * this.phasePriceWeights.Length);
            FixedTargetSlots = fixedTargetSlots;
            ChoiceTargetSlots = choiceTargetSlots;
            SlotCount = checked(fixedTargetSlots + choiceTargetSlots);
            Cards = cards;
            CardRemoval = cardRemoval;
            TotalSlotCount = checked(SlotCount + (cards?.SlotCount ?? 0));
            RerollPriceStep = rerollPriceStep;
            DieChoiceSurcharge = dieChoiceSurcharge;
            FaceChoiceSurcharge = faceChoiceSurcharge;
            Products = Array.AsReadOnly(catalog.OrderBy(product => product.Id).ToArray());
        }

        public ShopSettings WithCards(ShopCardSettings cards, int? phaseSize = null) =>
            new ShopSettings(phaseSize ?? PhaseSize, FixedTargetSlots, ChoiceTargetSlots, RerollPriceStep,
                DieChoiceSurcharge, FaceChoiceSurcharge, Products, tierPrices, rarityWeights,
                phasePriceWeights, cards, CardRemoval);

        public int GetPhaseIndex(int visitNumber)
        {
            if (visitNumber < 1 || visitNumber > VisitCount)
                throw new ArgumentOutOfRangeException(nameof(visitNumber));

            return (visitNumber - 1) / PhaseSize;
        }

        public int BasePrice(ShopTier tier) => tierPrices[(int)tier];

        internal int CommonWeight => rarityWeights[0];
        internal int RareWeight => rarityWeights[1];
        internal int SpecialWeight => rarityWeights[2];
        internal int CommonTierWeight(int phaseIndex, int tier) => phasePriceWeights[phaseIndex][tier];

        private static int[] CopyWeights(IReadOnlyList<int> weights, int count, string parameter)
        {
            if (weights == null || weights.Count != count || weights.Any(weight => weight < 0))
                throw new ArgumentException("Supply nonnegative weights in the documented order.", parameter);

            long total = weights.Sum(weight => (long)weight);
            if (total == 0 || total > int.MaxValue)
                throw new ArgumentException("Total weight must be positive and fit in a signed integer.", parameter);

            return weights.ToArray();
        }
    }
}
