using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;

namespace Game.Core.Shop
{
    public enum ShopCardTier
    {
        Normal,
        Strong
    }

    public sealed class ShopCardProduct
    {
        public CardDefinition Card { get; }
        public ShopCardTier Tier { get; }
        public bool IsBasic { get; }

        public ShopCardProduct(CardDefinition card, ShopCardTier tier, bool isBasic = false)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            if (tier != ShopCardTier.Normal && tier != ShopCardTier.Strong)
                throw new ArgumentOutOfRangeException(nameof(tier));
            Tier = tier;
            IsBasic = isBasic;
        }
    }

    public sealed class ShopCardSettings
    {
        private readonly IReadOnlyList<ShopCardProduct> flatPool;
        private readonly ShopCardProduct[] normalPool;
        private readonly ShopCardProduct[] strongPool;
        private readonly int normalDrawWeight;
        private readonly int totalDrawWeight;

        public int SlotCount { get; }
        public int NormalPrice { get; }
        public int StrongPrice { get; }
        public IReadOnlyList<ShopCardProduct> Products { get; }

        public ShopCardSettings(int slotCount, int normalPrice, int strongPrice, IEnumerable<ShopCardProduct> products)
            : this(slotCount, normalPrice, strongPrice, products, null, 0)
        {
        }

        public ShopCardSettings(int slotCount, int normalPrice, int strongPrice, IEnumerable<ShopCardProduct> products,
            int normalWeight, int strongWeight)
            : this(slotCount, normalPrice, strongPrice, products, (int?)normalWeight, strongWeight)
        {
        }

        private ShopCardSettings(int slotCount, int normalPrice, int strongPrice, IEnumerable<ShopCardProduct> products,
            int? normalWeight, int strongWeight)
        {
            if (slotCount < 0)
                throw new ArgumentOutOfRangeException(nameof(slotCount));
            if (normalPrice <= 0)
                throw new ArgumentOutOfRangeException(nameof(normalPrice));
            if (strongPrice <= 0)
                throw new ArgumentOutOfRangeException(nameof(strongPrice));
            if (products == null)
                throw new ArgumentNullException(nameof(products));

            var catalog = products.ToArray();
            if (Array.Exists(catalog, product => product == null))
                throw new ArgumentException("A card shop catalog cannot contain a null product.", nameof(products));
            if (catalog.Select(product => product.Card.Id).Distinct(StringComparer.Ordinal).Count() != catalog.Length)
                throw new ArgumentException("Card IDs must be unique in the catalog.", nameof(products));

            SlotCount = slotCount;
            NormalPrice = normalPrice;
            StrongPrice = strongPrice;
            Products = Array.AsReadOnly(catalog.Where(product => !product.IsBasic)
                .OrderBy(product => product.Card.Id, StringComparer.Ordinal).ToArray());

            if (!normalWeight.HasValue)
            {
                flatPool = Products;
                return;
            }

            long totalWeight = (long)normalWeight.Value + strongWeight;
            if (normalWeight.Value < 0 || strongWeight < 0 || totalWeight <= 0 || totalWeight > int.MaxValue)
                throw new ArgumentException("Card tier weights must be nonnegative and have a positive integer total.");

            normalPool = normalWeight.Value == 0 ? Array.Empty<ShopCardProduct>()
                : Products.Where(product => product.Tier == ShopCardTier.Normal).ToArray();
            strongPool = strongWeight == 0 ? Array.Empty<ShopCardProduct>()
                : Products.Where(product => product.Tier == ShopCardTier.Strong).ToArray();

            if (normalPool.Length == 0 || strongPool.Length == 0)
            {
                flatPool = normalPool.Length > 0 ? normalPool : strongPool;
                return;
            }

            normalDrawWeight = normalWeight.Value;
            totalDrawWeight = (int)totalWeight;
        }

        internal ShopCardProduct Draw(Random random)
        {
            if (flatPool != null)
                return flatPool.Count == 0 ? null : flatPool[random.Next(flatPool.Count)];

            var tier = random.Next(totalDrawWeight) < normalDrawWeight ? normalPool : strongPool;
            return tier[random.Next(tier.Length)];
        }

        internal int Price(ShopCardTier tier) => tier == ShopCardTier.Normal ? NormalPrice : StrongPrice;
    }
}
