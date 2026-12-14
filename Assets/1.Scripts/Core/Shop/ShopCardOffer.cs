using System.Numerics;
using Game.Core.Combat;

namespace Game.Core.Shop
{
    public sealed class ShopCardOffer
    {
        public int SlotIndex { get; }
        public ShopCardProduct Product { get; }
        public int? Cost { get; }
        public bool IsSold { get; internal set; }
        public bool IsAvailable { get; internal set; }

        internal ShopCardOffer(int slotIndex, ShopCardProduct product, int? cost)
        {
            SlotIndex = slotIndex;
            Product = product;
            Cost = cost;
            IsAvailable = product != null;
        }
    }

    public sealed class ShopCardPurchaseResult
    {
        public ShopCardOffer Offer { get; }
        public CardDefinition Card => Offer.Product.Card;
        public int Cost { get; }
        public BigInteger RemainingBalance { get; }

        internal ShopCardPurchaseResult(ShopCardOffer offer, int cost, BigInteger remainingBalance)
        {
            Offer = offer;
            Cost = cost;
            RemainingBalance = remainingBalance;
        }
    }
}
