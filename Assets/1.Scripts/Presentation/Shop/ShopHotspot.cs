using System;
using UnityEngine;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 마우스로 누르거나 올릴 수 있는 칸에 붙는 표식. ShopScreen이 카메라 레이캐스트로 이 컴포넌트를 찾아
    /// 호버·클릭 콜백을 부른다. 입력 장치를 직접 읽지 않는다(IShopPointer가 담당).
    /// </summary>
    public sealed class ShopHotspot : MonoBehaviour
    {
        public Action Click;
        public Action<bool> Hover;
        public bool Interactable = true;
    }
}
