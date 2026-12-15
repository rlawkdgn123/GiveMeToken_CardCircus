using System;
using System.Numerics;
using Game.Core.Combat;

namespace Game.Core.Shop
{
    /// <summary>상점 카드 제거 서비스 칸 설정(T76, 임시). 데이터 표 ShopSimulation.json의 cardRemoval 행.</summary>
    public sealed class CardRemovalSettings
    {
        /// <summary>이번 판 첫 제거 가격(체력).</summary>
        public int BasePrice { get; }

        /// <summary>제거할 때마다 다음 가격에 더하는 값. 상점 방문을 넘어 누적한다.</summary>
        public int PriceStep { get; }

        /// <summary>덱이 이 장수 이하면 제거할 수 없다(시작 손패 장수 이상이어야 한다).</summary>
        public int MinimumDeckSize { get; }

        public CardRemovalSettings(int basePrice, int priceStep, int minimumDeckSize)
        {
            if (basePrice <= 0)
                throw new ArgumentOutOfRangeException(nameof(basePrice));
            if (priceStep < 0)
                throw new ArgumentOutOfRangeException(nameof(priceStep));
            if (minimumDeckSize < 1)
                throw new ArgumentOutOfRangeException(nameof(minimumDeckSize));

            BasePrice = basePrice;
            PriceStep = priceStep;
            MinimumDeckSize = minimumDeckSize;
        }

        /// <summary>가격 = 기본 가격 + 증가분 × 이번 판에 이미 제거한 횟수.</summary>
        public BigInteger PriceAfter(int completedRemovals)
        {
            if (completedRemovals < 0)
                throw new ArgumentOutOfRangeException(nameof(completedRemovals));
            return BasePrice + (BigInteger)PriceStep * completedRemovals;
        }
    }

    /// <summary>카드 제거 칸을 지금 쓸 수 없는 이유.</summary>
    public enum CardRemovalBlock
    {
        None,
        /// <summary>이 상점 설정에 카드 제거가 없다.</summary>
        NotOffered,
        /// <summary>이번 상점 방문에서 이미 제거했다(방문당 1회).</summary>
        UsedThisVisit,
        /// <summary>덱이 최소 장수라 더 줄일 수 없다.</summary>
        DeckAtMinimum
    }

    /// <summary>카드 제거 칸의 현재 가격과 사용 가능 여부. 화면은 이 값을 그대로 표시한다.</summary>
    public readonly struct CardRemovalQuote
    {
        /// <summary>지금 제거하면 낼 가격. 카드 제거가 없는 상점이면 null.</summary>
        public BigInteger? Price { get; }
        public CardRemovalBlock Block { get; }
        public bool IsAvailable => Block == CardRemovalBlock.None;

        internal CardRemovalQuote(BigInteger? price, CardRemovalBlock block)
        {
            Price = price;
            Block = block;
        }
    }

    /// <summary>
    /// 카드 제거 결과. 결제로 사망하면(T56 치명 결제) 체력은 빠지고 Completed는 false, 카드는 덱에 남는다.
    /// </summary>
    public sealed class CardRemovalResult
    {
        /// <summary>덱에서 뺀 카드. 결제로 사망해 처리되지 않았으면 null.</summary>
        public CardDefinition RemovedCard { get; }

        /// <summary>제거를 요청한 덱 위치(RunProgression.Deck 기준, 0부터).</summary>
        public int DeckIndex { get; }

        public BigInteger Cost { get; }
        public BigInteger RemainingBalance { get; }
        public bool Completed { get; }

        public CardRemovalResult(CardDefinition removedCard, int deckIndex, BigInteger cost, BigInteger remainingBalance,
            bool completed)
        {
            RemovedCard = removedCard;
            DeckIndex = deckIndex;
            Cost = cost;
            RemainingBalance = remainingBalance;
            Completed = completed;
        }
    }
}
