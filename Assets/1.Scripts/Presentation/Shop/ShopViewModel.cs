using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;

namespace Game.Presentation.Shop
{
    public enum ShopItemKind
    {
        Dice,
        Card
    }

    /// <summary>결제 후 체력과 사망 여부. 두 값 모두 Core 판정을 그대로 옮긴 것이어야 한다(화면이 뺄셈 규칙을 만들지 않음).</summary>
    public readonly struct ShopFatalPreview
    {
        public BigInteger HealthAfterPayment { get; }
        public bool WouldBeFatal { get; }

        public ShopFatalPreview(BigInteger healthAfterPayment, bool wouldBeFatal)
        {
            HealthAfterPayment = healthAfterPayment;
            WouldBeFatal = wouldBeFatal;
        }
    }

    /// <summary>
    /// 사망 경고(ART_BIBLE §6.11) 판정 공급자. 현재 Core 상점에는 이 판정이 없어 기본값은 null(경고 없음)이다.
    /// Core/App이 구매·리롤의 결제 후 체력과 사망 판정을 주면 그 값을 돌려주는 구현만 연결한다.
    /// </summary>
    public interface IShopFatalitySource
    {
        ShopFatalPreview? ForModification(ShopPurchaseOption option);
        ShopFatalPreview? ForCard(ShopCardOffer offer);
        ShopFatalPreview? ForReroll();
        ShopFatalPreview? ForCardReroll() => null;
        /// <summary>카드 제거의 결제 후 체력(Core 값). 기본 구현은 null(경고 없음).</summary>
        ShopFatalPreview? ForCardRemoval() => null;
    }

    /// <summary>카드 제거 칸의 읽기 전용 스냅샷(T76). 가격·가능 여부·이유는 Core 견적 그대로다(화면 계산 없음).</summary>
    public sealed class ShopRemovalView
    {
        public BigInteger? Price { get; }
        public CardRemovalBlock Block { get; }
        public ShopFatalPreview? Fatal { get; }
        public bool IsAvailable => Block == CardRemovalBlock.None;
        public bool WouldBeFatal => Fatal.HasValue && Fatal.Value.WouldBeFatal;

        public ShopRemovalView(BigInteger? price, CardRemovalBlock block, ShopFatalPreview? fatal = null)
        {
            Price = price;
            Block = block;
            Fatal = fatal;
        }
    }

    /// <summary>진열 한 칸의 읽기 전용 스냅샷. Core 상태를 그대로 옮기며 가격·가용성은 Core 값이다(A-8).</summary>
    public sealed class ShopItemView
    {
        public ShopItemKind Kind { get; }
        /// <summary>해당 줄 안의 칸 번호.</summary>
        public int SlotIndex { get; }
        public bool IsSold { get; }
        public bool IsAvailable { get; }
        /// <summary>표시할 가격(체력 단위). 구매 불가 칸은 Core가 가격을 주지 않아 null.</summary>
        public BigInteger? Price { get; }

        // 주사위 상품
        public ShopOffer Offer { get; }
        public ShopTier Tier { get; }
        public int? AssignedTargetIndex { get; }
        public bool NeedsFaceSelection { get; }
        public IReadOnlyList<ShopPurchaseOption> Options { get; }

        // 카드 상품
        public ShopCardOffer CardOffer { get; }
        public CardDefinition Card { get; }
        public ShopCardTier CardTier { get; }

        public int ProductId => Offer?.Product.Id ?? 0;

        /// <summary>결제 후 체력(Core 값). 공급자가 없거나 가격을 모르면 null.</summary>
        public ShopFatalPreview? Fatal { get; }
        public bool WouldBeFatal => Fatal.HasValue && Fatal.Value.WouldBeFatal;

        public ShopItemView(ShopOffer offer, IReadOnlyList<ShopPurchaseOption> options,
            IShopFatalitySource fatality = null)
        {
            Kind = ShopItemKind.Dice;
            Offer = offer;
            SlotIndex = offer.SlotIndex;
            IsSold = offer.IsSold;
            IsAvailable = offer.IsAvailable;
            Tier = offer.Product.Tier;
            AssignedTargetIndex = offer.AssignedTargetIndex;
            NeedsFaceSelection = DiceModification.RequiresFaceSelection(offer.Product.Id);
            Options = options.Where(option => ReferenceEquals(option.Offer, offer)).ToArray();
            Price = Options.Count > 0 ? Options[0].Cost : (BigInteger?)null;
            // 같은 상품은 대상·면이 달라도 가격이 같으므로 첫 선택지로 묻는다.
            Fatal = Options.Count > 0 && fatality != null ? fatality.ForModification(Options[0]) : null;
        }

        public ShopItemView(ShopCardOffer offer, IShopFatalitySource fatality = null)
        {
            Kind = ShopItemKind.Card;
            CardOffer = offer;
            SlotIndex = offer.SlotIndex;
            IsSold = offer.IsSold;
            IsAvailable = offer.IsAvailable;
            Card = offer.Product?.Card;
            CardTier = offer.Product?.Tier ?? ShopCardTier.Normal;
            Price = offer.Cost.HasValue ? new BigInteger(offer.Cost.Value) : (BigInteger?)null;
            Options = Array.Empty<ShopPurchaseOption>();
            Fatal = offer.IsAvailable && fatality != null ? fatality.ForCard(offer) : null;
        }

        /// <summary>대상 주사위를 고를 수 있는 번호들(0부터, 오름차순). 지정 칸은 한 개.</summary>
        public IReadOnlyList<int> SelectableTargets =>
            Options.Select(option => option.TargetIndex).Distinct().OrderBy(index => index).ToArray();

        /// <summary>대상 주사위 안에서 개조 대상으로 고를 수 있는 면 번호들(면 선택 상품만).</summary>
        public IReadOnlyList<int> SelectableFaces(int targetIndex) =>
            Options.Where(option => option.TargetIndex == targetIndex && option.FaceIndex.HasValue)
                .Select(option => option.FaceIndex.Value).OrderBy(index => index).ToArray();

        public ShopPurchaseOption FindOption(int targetIndex, int? faceIndex) =>
            Options.FirstOrDefault(option => option.TargetIndex == targetIndex && option.FaceIndex == faceIndex);
    }

    /// <summary>
    /// 상점 화면이 읽는 스냅샷. RunProgression의 현재 상점 상태를 호출 시점에 복사하며 규칙은 계산하지 않는다.
    /// 구매·리롤 뒤에는 Capture를 다시 불러 새 스냅샷으로 화면을 갱신한다.
    /// </summary>
    public sealed class ShopViewModel
    {
        public IReadOnlyList<ShopItemView> DiceItems { get; }
        public IReadOnlyList<ShopItemView> CardItems { get; }
        public IReadOnlyList<SixSidedDie> Dice { get; }
        public BigInteger Health { get; }
        public BigInteger? NextRerollCost { get; }
        public BigInteger? NextCardRerollCost { get; }
        public ShopFatalPreview? CardRerollFatal { get; }
        /// <summary>리롤의 결제 후 체력(Core 값). 공급자가 없으면 null.</summary>
        public ShopFatalPreview? RerollFatal { get; }
        public bool RerollWouldBeFatal => RerollFatal.HasValue && RerollFatal.Value.WouldBeFatal;
        /// <summary>상점 단계가 열려 있는지. 사망 등으로 닫히면 false.</summary>
        public bool IsOpen { get; }
        /// <summary>현재 덱(Core 그대로). 덱 보기 목록이 읽는다.</summary>
        public IReadOnlyList<CardDefinition> Deck { get; }
        /// <summary>카드 제거 칸. null이면 이 상점에 없음(칸을 숨긴다).</summary>
        public ShopRemovalView Removal { get; }
        /// <summary>카드 제거 최소 덱 장수(Core 설정). 설정이 없으면 null.</summary>
        public int? MinimumDeckSize { get; }
        /// <summary>덱 목록 정렬 등급 순위(Core 카탈로그 기준 강한 0·일반 1·기본 2). 공급자가 없으면 모두 기본(2).</summary>
        public Func<CardDefinition, int> CardGradeRank { get; }

        public ShopViewModel(IReadOnlyList<ShopItemView> diceItems, IReadOnlyList<ShopItemView> cardItems,
            IReadOnlyList<SixSidedDie> dice, BigInteger health, BigInteger? nextRerollCost,
            ShopFatalPreview? rerollFatal = null, bool isOpen = true, IReadOnlyList<CardDefinition> deck = null,
            ShopRemovalView removal = null, int? minimumDeckSize = null, Func<CardDefinition, int> cardGradeRank = null,
            BigInteger? nextCardRerollCost = null, ShopFatalPreview? cardRerollFatal = null)
        {
            MinimumDeckSize = minimumDeckSize;
            CardGradeRank = cardGradeRank ?? (_ => 2);
            Removal = removal;
            Deck = deck ?? Array.Empty<CardDefinition>();
            DiceItems = diceItems;
            CardItems = cardItems;
            Dice = dice;
            Health = health;
            NextRerollCost = nextRerollCost;
            NextCardRerollCost = nextCardRerollCost;
            CardRerollFatal = cardRerollFatal;
            RerollFatal = rerollFatal;
            IsOpen = isOpen;
        }

        public static ShopViewModel Capture(RunProgression run, IShopFatalitySource fatality = null)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            if (run.Phase != RunPhase.Shop)
                return new ShopViewModel(Array.Empty<ShopItemView>(), Array.Empty<ShopItemView>(), run.Dice, run.Health,
                    null, null, false);

            var options = run.GetModificationOptions();
            var diceItems = run.ModificationOffers.Select(offer => new ShopItemView(offer, options, fatality)).ToArray();
            var cardItems = run.CardOffers.Select(offer => new ShopItemView(offer, fatality)).ToArray();
            var quote = run.CardRemovalQuote;
            var removal = quote.HasValue && quote.Value.Block != CardRemovalBlock.NotOffered
                ? new ShopRemovalView(quote.Value.Price, quote.Value.Block, fatality?.ForCardRemoval())
                : null;
            return new ShopViewModel(diceItems, cardItems, run.Dice, run.Health, run.NextRerollCost,
                fatality?.ForReroll(), true, run.Deck, removal, run.MinimumDeckSize, run.CardGradeRank,
                run.NextCardRerollCost, fatality?.ForCardReroll());
        }
    }
}
