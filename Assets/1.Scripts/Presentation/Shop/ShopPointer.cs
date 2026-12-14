using UnityEngine;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 화면의 마우스 입력 추상화. 프로젝트의 입력 처리가 새 Input System 전용(activeInputHandler=1)이라
    /// 화면 코드는 이 인터페이스만 본다. 이 asmdef는 Unity.InputSystem을 참조하지 않으므로
    /// 실제 구현(InputSystemShopPointer)은 asmdef 참조가 추가되면 켠다(아트 팀장·프로그래밍 협의 항목).
    /// </summary>
    public interface IShopPointer
    {
        Vector2 ScreenPosition { get; }
        bool PrimaryPressedThisFrame { get; }
        bool SecondaryPressedThisFrame { get; }
        bool CancelPressedThisFrame { get; }
    }

#if GAME_PRESENTATION_INPUTSYSTEM
    /// <summary>
    /// 새 Input System 구현. Game.Presentation.asmdef에 Unity.InputSystem 참조와
    /// GAME_PRESENTATION_INPUTSYSTEM 정의(versionDefines)를 추가하면 컴파일된다.
    /// </summary>
    public sealed class InputSystemShopPointer : IShopPointer
    {
        public Vector2 ScreenPosition =>
            UnityEngine.InputSystem.Mouse.current != null
                ? UnityEngine.InputSystem.Mouse.current.position.ReadValue() : Vector2.zero;

        public bool PrimaryPressedThisFrame =>
            UnityEngine.InputSystem.Mouse.current != null
            && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;

        public bool SecondaryPressedThisFrame =>
            UnityEngine.InputSystem.Mouse.current != null
            && UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame;

        public bool CancelPressedThisFrame =>
            UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
    }
#endif
}
