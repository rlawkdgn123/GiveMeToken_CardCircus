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
        public int SlotCount { get; }
        public int NormalPrice { get; }
        public int StrongPrice { get; }
        public IReadOnlyList<ShopCardProduct> Products { get; }

        public ShopCardSettings(int slotCount, int normalPrice, int strongPrice, IEnumerable<ShopCardProduct> products)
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
        }

        internal int Price(ShopCardTier tier) => tier == ShopCardTier.Normal ? NormalPrice : StrongPrice;
    }
}
