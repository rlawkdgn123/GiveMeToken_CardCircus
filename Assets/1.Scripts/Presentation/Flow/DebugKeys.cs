#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 임시 디버그 키(사용자 지시 2026-12-16). 지울 때: 이 파일 + 코어의 DEBUG 표시 메서드
// (RunProgression.DebugWinBattle·DebugSetHealth, BattleState.DebugWin·DebugSetHealth) + GameFlow의 DEBUG 블록(AddComponent 한 줄, DebugFinishBattle).
// 에디터와 Development Build에서만 컴파일된다(릴리스 빌드에서는 코드째 빠진다).
using System.Numerics;
using Game.App.Runs;
using Game.Presentation.Battle;
using Game.Presentation.Shop;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Flow
{
    /// <summary>
    /// 임시 디버그 키 입력. GameFlow.Ensure()가 흐름 오브젝트에 한 번 붙여 런 내내 유지한다(씬마다 붙이지 않음).
    /// 키 목록: O = 체력 <see cref="DebugHealth"/>, P = 지금 전투 즉시 승리(정상 승리 흐름).
    /// </summary>
    public sealed class DebugKeys : MonoBehaviour
    {
        /// <summary>O 키: 체력 상한이 없어(T2) 임시로 정한 값.</summary>
        public const int DebugHealth = 999;

        private void Update()
        {
            if(SettingsOverlay.Blocked)return;
            var keyboard = Keyboard.current;
            var flow = GameFlow.Current;
            if (keyboard == null || flow == null || flow.Run == null)
                return;

            if (keyboard.oKey.wasPressedThisFrame)
                SetHealth(flow.Run);
            if (keyboard.pKey.wasPressedThisFrame)
                flow.DebugFinishBattle();
        }

        private static void SetHealth(RunProgression run)
        {
            if (run.Phase == RunPhase.Dead || run.Phase == RunPhase.Cleared)
                return;

            run.DebugSetHealth(DebugHealth);
            Debug.Log($"디버그 키 O: 체력 {DebugHealth}");

            // 화면 숫자 갱신: 전투는 공개 HealthMeter, 상점은 공개 Refresh. 그 밖의 화면에는 체력 표시가 없다.
            var battleScreen = FindAnyObjectByType<BattleScreen>();
            if (battleScreen != null && run.Battle != null)
                battleScreen.HealthMeter.Show(run.Battle.PlayerHealth);

            var shopScreen = FindAnyObjectByType<ShopScreen>();
            if (shopScreen != null && run.Phase == RunPhase.Shop)
                shopScreen.Refresh(false);

            // 챕터·노드 화면과 이벤트 화면의 체력 간판은 공개 갱신이 없다(아트 파일). 다음 화면 진입 때 반영된다.
            if (battleScreen == null && shopScreen == null)
                Debug.Log("디버그 키 O: 이 화면의 체력 간판은 다음 화면 진입 때 반영된다(체력 값은 이미 바뀜)");
        }
    }
}
#endif
