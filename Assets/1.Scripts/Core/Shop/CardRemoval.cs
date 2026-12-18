using System;
using System.Collections.Generic;
using System.Linq;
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
        DeckAtMinimum,
        /// <summary>덱에 제거할 수 있는 카드(<see cref="CardDefinition.Removable"/>)가 하나도 없다(T104). 화면 이유 문구는 일반 막힘 문구.</summary>
        NoRemovableCard
    }

    /// <summary>
    /// 카드 제거 판정(T104). 기본 카드(10000·10100)처럼 <see cref="CardDefinition.Removable"/>이 false인 카드는 고를 수 없고,
    /// 덱에 제거할 수 있는 카드가 없으면 제거 칸이 비활성이다. 상점 칸의 가격·방문당 1회·최소 덱 장수 판정(<c>ShopState.QuoteCardRemoval</c>)에
    /// 덱 내용 판정을 더하는 공개 함수들이다.
    /// </summary>
    public static class CardRemoval
    {
        /// <summary>이 카드를 제거 대상으로 고를 수 있는가.</summary>
        public static bool IsRemovable(CardDefinition card) => card != null && card.Removable;

        /// <summary>덱에 제거할 수 있는 카드가 하나라도 있는가.</summary>
        public static bool HasRemovable(IEnumerable<CardDefinition> deck)
        {
            if (deck == null)
                throw new ArgumentNullException(nameof(deck));
            return deck.Any(IsRemovable);
        }

        /// <summary>
        /// 상점 칸 판정(quote)에 덱 내용 판정을 더한다. quote가 사용 가능이고 덱에 제거할 수 있는 카드가 없으면
        /// 같은 가격에 <see cref="CardRemovalBlock.NoRemovableCard"/>로 막는다. 이미 막혀 있으면 그대로 돌려준다.
        /// </summary>
        public static CardRemovalQuote WithDeck(CardRemovalQuote quote, IEnumerable<CardDefinition> deck)
        {
            if (!quote.IsAvailable || HasRemovable(deck))
                return quote;
            return new CardRemovalQuote(quote.Price, CardRemovalBlock.NoRemovableCard);
        }

        /// <summary>
        /// 덱의 deckIndex번 카드를 제거 대상으로 고를 수 있는가: 범위 안이고 <see cref="CardDefinition.Removable"/>이 true.
        /// Removable false(기본 카드)를 고르면 거절하는 판정이다(T104). 칸 사용 가능 여부(quote)는 따로 본다.
        /// </summary>
        public static bool CanRemoveAt(IReadOnlyList<CardDefinition> deck, int deckIndex)
        {
            if (deck == null)
                throw new ArgumentNullException(nameof(deck));
            return deckIndex >= 0 && deckIndex < deck.Count && IsRemovable(deck[deckIndex]);
        }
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
