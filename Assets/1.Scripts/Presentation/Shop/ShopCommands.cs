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
        void Leave();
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
    }
}
