using System.Numerics;
using Game.Core.Combat;

namespace Game.Core.Shop
{
    public sealed class ShopCardOffer
    {
        public int SlotIndex { get; }
        public ShopCardProduct Product { get; }

        /// <summary>이 칸의 카드(빈 칸이면 null). 기본 카드는 상점에 나오지 않는다(T104).</summary>
        public CardDefinition Card => Product?.Card;

        /// <summary>이 칸의 판매 등급(Normal·Strong). 빈 칸이면 null.</summary>
        public ShopCardTier? Tier => Product?.Tier;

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
        public CardDefinition Card => Completed ? Offer.Product.Card : null;
        public int Cost { get; }
        public BigInteger RemainingBalance { get; }
        public bool Completed { get; }

        internal ShopCardPurchaseResult(ShopCardOffer offer, int cost, BigInteger remainingBalance, bool completed)
        {
            Offer = offer;
            Cost = cost;
            RemainingBalance = remainingBalance;
            Completed = completed;
        }
    }
}
