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

    /// <summary>
    /// 상점에 나오는 카드 한 종(T102·T105). 등급은 카드의 <see cref="CardDefinition.Tier"/>(Normal·Strong)에서 오고,
    /// 기본 카드(10000·10100)는 상점에 없으므로 만들 수 없다(예외).
    /// </summary>
    public sealed class ShopCardProduct
    {
        public CardDefinition Card { get; }
        public ShopCardTier Tier { get; }

        /// <summary>호환용: 상점 상품은 기본 카드가 될 수 없어 늘 false다.</summary>
        public bool IsBasic => Card.IsBasic;

        public ShopCardProduct(CardDefinition card)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            switch (card.Tier)
            {
                case CardTier.Normal:
                    Tier = ShopCardTier.Normal;
                    break;
                case CardTier.Strong:
                    Tier = ShopCardTier.Strong;
                    break;
                default:
                    throw new ArgumentException($"Card '{card.Id}' is a basic card and is not sold in the shop.", nameof(card));
            }
        }

        /// <summary>등급을 따로 적는 형태. 카드의 등급과 같아야 한다.</summary>
        public ShopCardProduct(CardDefinition card, ShopCardTier tier)
            : this(card)
        {
            if (tier != Tier)
                throw new ArgumentException($"Card '{card.Id}' is {card.Tier}, not {tier}.", nameof(tier));
        }
    }

    public sealed class ShopCardSettings
    {
        private readonly IReadOnlyList<ShopCardProduct> flatPool;
        private readonly ShopCardProduct[] normalPool;
        private readonly ShopCardProduct[] strongPool;
        private readonly int normalDrawWeight;
        private readonly int totalDrawWeight;
        private readonly int[] cumulative;

        public ShopCardSettings(int slots, int normal, int strong, IEnumerable<ShopCardProduct> products,
            Func<CardDefinition, int> weight) : this(slots, normal, strong, products)
        {
            if (weight == null) throw new ArgumentNullException(nameof(weight));
            cumulative = new int[Products.Count];
            for (int i = 0; i < cumulative.Length; i++)
            {
                int value = weight(Products[i].Card);
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(weight));
                cumulative[i] = checked((i == 0 ? 0 : cumulative[i - 1]) + value);
            }
            if (cumulative.Length == 0 || cumulative.Last() == 0)
                throw new ArgumentException("A weighted pool must have a positive total.", nameof(weight));
        }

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

            // 등급 기본가는 항상 허용한다. 일반 등급의 추가 가격만 두 기본가 사이로 제한한다.
            foreach (var product in catalog)
            {
                var price = product.Card.Price;
                bool valid = product.Tier == ShopCardTier.Normal
                    ? price == normalPrice || (price > normalPrice && price < strongPrice)
                    : price == strongPrice;
                if (!valid)
                    throw new ArgumentException(
                        $"Card '{product.Card.Id}' price {price?.ToString() ?? "none"} is invalid for {product.Tier}.",
                        nameof(products));
            }

            SlotCount = slotCount;
            NormalPrice = normalPrice;
            StrongPrice = strongPrice;
            Products = Array.AsReadOnly(catalog.OrderBy(product => product.Card.Id, StringComparer.Ordinal).ToArray());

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

        /// <summary>
        /// 카드 카탈로그 전체(기본 카드 포함)에서 상점 카드 표를 만든다. 기본 카드(10000·10100)는 상점에 없으므로 건너뛴다.
        /// 가중치를 주지 않으면 등급 구분 없이 고르게 뽑는다.
        /// </summary>
        public static ShopCardSettings FromCatalog(int slotCount, int normalPrice, int strongPrice,
            IEnumerable<CardDefinition> cards, int? normalWeight = null, int strongWeight = 0)
        {
            if (cards == null)
                throw new ArgumentNullException(nameof(cards));
            var products = cards.Where(card => card != null && !card.IsBasic).Select(card => new ShopCardProduct(card)).ToArray();
            return normalWeight.HasValue
                ? new ShopCardSettings(slotCount, normalPrice, strongPrice, products, normalWeight.Value, strongWeight)
                : new ShopCardSettings(slotCount, normalPrice, strongPrice, products);
        }

        internal ShopCardProduct Draw(Random random)
        {
            if (cumulative != null)
            {
                int roll = random.Next(cumulative[cumulative.Length - 1]);
                int left = 0, right = cumulative.Length - 1;
                while (left < right)
                {
                    int mid = left + (right - left) / 2;
                    if (roll < cumulative[mid]) right = mid;
                    else left = mid + 1;
                }
                return Products[left];
            }
            if (flatPool != null)
                return flatPool.Count == 0 ? null : flatPool[random.Next(flatPool.Count)];

            var tier = random.Next(totalDrawWeight) < normalDrawWeight ? normalPool : strongPool;
            return tier[random.Next(tier.Length)];
        }

    }
}
