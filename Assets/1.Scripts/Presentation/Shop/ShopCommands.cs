using System;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 화면이 App에 보내는 명령 묶음(A-8: 구매, 리롤, 나가기). 화면은 규칙을 판단하지 않고
    /// 결과(성공/거절)만 받아 연출한다. 실제 구현은 RunProgression을 감싼다. 테스트는 가짜 구현을 쓴다.
    /// </summary>
    public interface IShopCommands
    {
        bool TryPurchaseModification(ShopItemView item, int targetIndex, int? faceIndex);
        bool TryPurchaseCard(ShopItemView item);
        bool TryReroll();
        bool TryCardReroll();
        void Leave();
        /// <summary>덱의 deckIndex 위치 카드를 제거한다(T76). 치명 결제면 체력만 빠지고 true(사망 흐름은 화면이 vm.IsOpen으로 안다).</summary>
        bool TryRemoveCard(int deckIndex) => false;
    }

    public sealed class RunShopCommands : IShopCommands
    {
        private readonly RunProgression run;

        public RunShopCommands(RunProgression run)
        {
            this.run = run ?? throw new ArgumentNullException(nameof(run));
        }

        public bool TryPurchaseModification(ShopItemView item, int targetIndex, int? faceIndex)
        {
            var option = item?.FindOption(targetIndex, faceIndex);
            return option != null && run.TryPurchaseModification(option, out _);
        }

        public bool TryPurchaseCard(ShopItemView item)
        {
            return item?.CardOffer != null && run.TryPurchaseCard(item.CardOffer, out _);
        }

        public bool TryReroll()
        {
            return run.TryReroll(out BigInteger _);
        }

        public void Leave() => run.LeaveShop();
        public bool TryCardReroll() => run.TryCardReroll(out _);

        public bool TryRemoveCard(int deckIndex) => run.TryRemoveCard(deckIndex, out _);
    }

    /// <summary>
    /// 사망 경고 판정을 RunProgression의 Preview* API(A-11)에서 그대로 가져온다. 화면은 뺄셈하지 않고
    /// 결제 후 체력(음수 포함)과 WouldBeFatal을 옮기기만 한다. null이면 현재 단계/견적이 무효라 경고 없음.
    /// </summary>
    public sealed class RunShopFatalitySource : IShopFatalitySource
    {
        private readonly RunProgression run;

        public RunShopFatalitySource(RunProgression run)
        {
            this.run = run ?? throw new ArgumentNullException(nameof(run));
        }

        public ShopFatalPreview? ForModification(Game.Core.Shop.ShopPurchaseOption option) =>
            option == null ? null : Convert(run.PreviewModificationPurchase(option));

        public ShopFatalPreview? ForCard(Game.Core.Shop.ShopCardOffer offer) =>
            offer == null ? null : Convert(run.PreviewCardPurchase(offer));

        public ShopFatalPreview? ForReroll() => Convert(run.PreviewReroll());
        public ShopFatalPreview? ForCardReroll() => Convert(run.PreviewCardReroll());

        public ShopFatalPreview? ForCardRemoval() => Convert(run.PreviewCardRemoval());

        private static ShopFatalPreview? Convert(HealthPaymentPreview? preview) =>
            preview.HasValue
                ? new ShopFatalPreview(preview.Value.HealthAfterPayment, preview.Value.WouldBeFatal)
                : (ShopFatalPreview?)null;
    }
}
