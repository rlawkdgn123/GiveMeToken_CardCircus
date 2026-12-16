using System;
using System.Linq;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Core.Progression;
using Game.Data.Combat;
using Game.Data.Events;
using Game.Data.Simulation;
using Game.Presentation.Battle;
using Game.Presentation.Events;
using Game.Presentation.Progression;
using Game.Presentation.Shop;
using Game.Presentation.Title;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation.Flow
{
    /// <summary>흐름이 어디까지 이어 가는가. 「새 게임」만 런 끝(사망·클리어)까지, 바로가기는 확인할 지점까지만.</summary>
    public enum FlowMode
    {
        FullRun,
        BattleOnly,
        ShopOnly,
        EventBattle
    }

    /// <summary>바로가기 모드가 끝을 판단하는 화면 끝 시점.</summary>
    public enum FlowStep
    {
        BattleFinished,
        ShopLeft
    }

    /// <summary>화면이 아직 없는 단계를 흐름이 대신 고르는 임시 자동 선택의 종류.</summary>
    public enum AutoStep
    {
        None,
        EventChoice,
        EventReward,
        BossReward
    }

    /// <summary>
    /// 씬 흐름(N39): 타이틀 → 챕터 선택·노드 선택 → 전투(또는 이벤트) → 상점 → 노드 선택 … → 보스 → 챕터 선택.
    /// 런 하나(<see cref="RunProgression"/>)를 씬 사이에 들고 다니며, 씬을 열 때마다 그 화면을
    /// Initialize(run, 끝났을 때 콜백)으로 시작하고, 콜백이 오면 지금 RunPhase에 맞는 다음 씬을 연다.
    /// 규칙은 코어가 정한다. 이 흐름은 화면 사이의 코어 명령(StartBattle·CompleteBattle)만 부른다.
    /// 씬 파일·화면 배치는 아트, 이 흐름과 씬 목록은 프로그래밍 담당(2026-12-16 총괄 분담).
    /// </summary>
    public sealed class GameFlow : MonoBehaviour
    {
        public const string BootstrapScene = "Bootstrap";
        public const string TitleScene = "Title";
        public const string ChapterNodeScene = "ChapterNode";
        public const string BattleScene = "Battle";
        public const string ShopScene = "Shop";
        public const string EventScene = "Event";
        public const string BossRewardScene = "BossReward";

        private string pendingScene;

        // 이번 보스의 진입 연출(챕터 노드 씬의 보스 확대 → 진입 확인)을 이미 열었는가. 전투를 시작하면 지운다.
        private bool bossShown;

        /// <summary>지금 흐름(씬 사이 유지). Bootstrap에서 시작하면 자동으로 만들어진다.</summary>
        public static GameFlow Current { get; private set; }

        /// <summary>진행 중인 런. 타이틀에서는 null.</summary>
        public RunProgression Run { get; private set; }

        /// <summary>일반·엘리트·보스 전투의 레버리지(10 = 1.0). 레버리지 고르기 화면이 생기기 전까지의 기본값.</summary>
        public int LeverageTenths { get; set; } = 10;

        /// <summary>지금 런이 어디까지 이어지는가(새 게임·바로가기). 타이틀로 돌아가면 FullRun으로 되돌린다.</summary>
        public FlowMode Mode { get; private set; } = FlowMode.FullRun;

        /// <summary>RunPhase마다 여는 씬. 같은 씬 안의 단계(챕터 선택 ↔ 노드 선택)는 화면이 직접 잇는다.</summary>
        public static string SceneFor(RunPhase phase)
        {
            switch (phase)
            {
                case RunPhase.ChapterSelect:
                case RunPhase.NodePreview:
                case RunPhase.NodeSelect:
                case RunPhase.ElitePreview:
                    return ChapterNodeScene;
                case RunPhase.BattleReady:
                case RunPhase.Battle:
                    return BattleScene;
                case RunPhase.Shop:
                    return ShopScene;
                case RunPhase.Event:
                case RunPhase.EventReward:
                    return EventScene;
                case RunPhase.BossReward:
                    return BossRewardScene;
                case RunPhase.Cleared:
                case RunPhase.Dead:
                    return TitleScene;
                default:
                    throw new ArgumentOutOfRangeException(nameof(phase), phase, null);
            }
        }

        /// <summary>
        /// 보스 진입 연출을 넣은 씬 결정. 보스 차례(BattleReady·보스)인데 이번 보스를 아직 보여 주지 않았다면
        /// 전투 대신 챕터·노드 씬(보스 카드 확대 → 진입 확인)을 먼저 연다. 그 밖에는 <see cref="SceneFor(RunPhase)"/>와 같다.
        /// </summary>
        public static string SceneFor(RunPhase phase, bool bossNext, bool bossShown)
        {
            if (phase == RunPhase.BattleReady && bossNext && !bossShown)
                return ChapterNodeScene;
            return SceneFor(phase);
        }

        /// <summary>
        /// 모드별 끝 판단: 이 화면이 끝났을 때 런을 접고 타이틀로 가는가.
        /// 전투만·이벤트 전투는 전투가 끝나면, 상점만은 상점을 나가면. 새 게임은 사망·클리어(코어 단계)까지 이어 간다.
        /// </summary>
        public static bool ReturnsToTitleAfter(FlowMode mode, FlowStep step)
        {
            switch (mode)
            {
                case FlowMode.BattleOnly:
                case FlowMode.EventBattle:
                    return step == FlowStep.BattleFinished;
                case FlowMode.ShopOnly:
                    return step == FlowStep.ShopLeft;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 화면이 아직 없는 단계의 임시 자동 선택 판단. Event 씬(이벤트 선택·보상)과 BossReward 씬이 빌드 목록에 있으면
        /// None(그 화면을 쓴다), 없으면 단계에 맞는 자동 선택.
        /// </summary>
        public static AutoStep AutoStepFor(RunPhase phase, bool eventSceneAvailable, bool bossRewardSceneAvailable)
        {
            switch (phase)
            {
                case RunPhase.Event:
                    return eventSceneAvailable ? AutoStep.None : AutoStep.EventChoice;
                case RunPhase.EventReward:
                    return eventSceneAvailable ? AutoStep.None : AutoStep.EventReward;
                case RunPhase.BossReward:
                    return bossRewardSceneAvailable ? AutoStep.None : AutoStep.BossReward;
                default:
                    return AutoStep.None;
            }
        }

        /// <summary>에디터에서 미리보기 메뉴(BattlePreviewMenu·ChapterPreviewMenu)로 들어온 Play에는 자동 시작이 끼어들지 않는다.</summary>
        public const string PreviewActiveSessionKey = "CardCircus.Preview.Active";

        /// <summary>흐름이 없으면 만든다(씬을 바꿔도 남는다).</summary>
        public static GameFlow Ensure()
        {
            if (Current != null) return Current;
            var host = new GameObject(nameof(GameFlow));
            DontDestroyOnLoad(host);
            Current = host.AddComponent<GameFlow>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            host.AddComponent<DebugKeys>(); // 임시 디버그 키(O 체력·P 즉시 승리). 지울 때 이 한 줄과 DebugKeys.cs
#endif
            return Current;
        }

        // Bootstrap 씬으로 시작했을 때만 흐름을 켠다(에디터 미리보기 메뉴로 다른 씬을 바로 열 때는 끼어들지 않는다).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartFromBootstrap()
        {
#if UNITY_EDITOR
            // 미리보기 메뉴로 들어온 Play에는 끼어들지 않는다.
            if (UnityEditor.SessionState.GetBool(PreviewActiveSessionKey, false))
                return;
#endif
            string sceneName = SceneManager.GetActiveScene().name;
            switch (sceneName)
            {
                case BootstrapScene:
                    Ensure().ShowTitle();
                    break;
                case TitleScene:
                    Ensure().StartInPlace(sceneName); // 이미 열린 타이틀을 다시 로드하지 않는다
                    break;
#if UNITY_EDITOR
                // 에디터에서 다른 씬으로 Play를 눌렀을 때: 그 씬 단독으로 시작한다(씬을 다시 로드하지 않음).
                case ChapterNodeScene:
                case BattleScene:
                case ShopScene:
                    Ensure().StartInPlace(sceneName);
                    break;
#endif
            }
        }

        // 지금 열려 있는 씬의 화면을 그 자리에서 시작한다. 타이틀은 타이틀 메뉴, 챕터·노드는 새 게임,
        // 전투는 「전투만」, 상점은 「상점만」 바로가기와 같다.
        private void StartInPlace(string sceneName)
        {
            int seed = Environment.TickCount;
            bossShown = false;
            switch (sceneName)
            {
                case TitleScene:
                    Run = null;
                    Mode = FlowMode.FullRun;
                    break;
                case ChapterNodeScene:
                    Run = CreateRun(seed);
                    Mode = FlowMode.FullRun;
                    break;
                case BattleScene:
                    if (!TryStartShortcutRun(seed, FlowMode.BattleOnly, ToFirstGeneralBattle)) return;
                    break;
                case ShopScene:
                    if (!TryStartShortcutRun(seed, FlowMode.ShopOnly,
                            run => ToFirstGeneralBattle(run) && WinFirstBattleForShop(run, LeverageTenths))) return;
                    break;
                default:
                    return;
            }

            HookUp(sceneName);
        }

        /// <summary>기본 데이터로 새 런을 만든다(시작 주사위 basic).</summary>
        public static RunProgression CreateRun(int seed)
        {
            var shop = SimulationDataLoader.LoadDefault();
            return new RunProgression(CombatDataLoader.LoadDefault(), shop.Settings.Shop, shop.StartingDice("basic"),
                seed, EventDataLoader.LoadDefault());
        }

        public void ShowTitle()
        {
            Run = null;
            Mode = FlowMode.FullRun;
            bossShown = false;
            Load(TitleScene);
        }

        public void StartNewRun(int seed)
        {
            Run = CreateRun(seed);
            Mode = FlowMode.FullRun;
            bossShown = false;
            Continue();
        }

        /// <summary>지금 RunPhase에 맞는 씬을 연다. 화면이 끝났을 때 부르는 콜백.</summary>
        public void Continue()
        {
            if (Run == null)
            {
                ShowTitle();
                return;
            }

            // 화면이 아직 없는 단계는 임시 자동 선택으로 건너뛴다(Event·BossReward 씬이 빌드 목록에 들어오면 그 화면을 쓴다).
            for (int guard = 0; guard < 8; guard++)
            {
                var auto = AutoStepFor(Run.Phase, Application.CanStreamedLevelBeLoaded(EventScene),
                    Application.CanStreamedLevelBeLoaded(BossRewardScene));
                if (auto == AutoStep.None) break;
                if (!RunAutoStep(auto)) return;
            }

            bool bossNext = Run.IsBossNext;
            var scene = SceneFor(Run.Phase, bossNext, bossShown);
            if (scene == TitleScene)
            {
                ShowTitle(); // 사망·클리어: 런을 끝내고 타이틀로
                return;
            }

            // 보스 연출 씬을 연다: 표시 처리해 두면 화면의 onEnter 콜백(Continue)이 다음엔 Battle 씬을 연다(무한 재진입 방지).
            if (bossNext && scene == ChapterNodeScene)
                bossShown = true;

            Load(scene);
        }

        private void Load(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"GameFlow: scene '{scene}' is not in the build list (phase {Run?.Phase}).");
                return;
            }

            pendingScene = scene;
            SceneManager.LoadScene(scene);
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != pendingScene) return;
            pendingScene = null;
            HookUp(scene.name);
        }

        // 열린 씬의 화면을 흐름에 연결한다(씬 로드 뒤, 또는 에디터·타이틀에서 그 자리에서 시작할 때).
        private void HookUp(string sceneName)
        {
            switch (sceneName)
            {
                case TitleScene:
                    Require<TitleScreen>(sceneName)?.Initialize(OnTitleMenu);
                    break;
                case ChapterNodeScene:
                    Require<ChapterNodeScreen>(sceneName)?.Initialize(Run, Continue);
                    break;
                case BattleScene:
                    bossShown = false; // 전투가 시작되면 다음 보스 차례를 위해 지운다
                    if (Run.Phase == RunPhase.BattleReady)
                        Run.StartBattle(LeverageTenths); // 이벤트 전투는 TryChooseEventOption이 이미 시작했다
                    Require<BattleScreen>(sceneName)?.Initialize(Run, OnBattleFinished);
                    break;
                case ShopScene:
                    Require<ShopScreen>(sceneName)?.Initialize(Run, Camera.main, new InputSystemShopPointer(), OnShopLeft);
                    break;
                case EventScene:
                    // 이벤트 선택·보상 화면(코어 명령 뒤 onFinished). 다음 씬은 Continue가 RunPhase로 정한다(이벤트 전투면 Battle).
                    Require<EventScreen>(sceneName)?.Initialize(Run, Continue);
                    break;
                default:
                    Debug.LogError($"GameFlow: no screen hookup for scene '{sceneName}'.");
                    break;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// DEBUG(임시, 사용자 지시 2026-12-16) P 키: 지금 전투를 즉시 승리시키고 평소 전투 끝 처리(CompleteBattle → 다음 단계)를 부른다.
        /// 전투 화면의 승리 연출은 건너뛴다.
        /// </summary>
        public void DebugFinishBattle()
        {
            if (Run == null || !Run.DebugWinBattle())
                return;

            Debug.Log("디버그 키 P: 전투 즉시 승리");
            OnBattleFinished(BattleStatus.Won);
        }
#endif

        private void OnBattleFinished(BattleStatus status)
        {
            Run.CompleteBattle(); // 상점·엘리트 공개·보스 보상·이벤트 보상·사망 중 다음 단계는 코어가 정한다
            if (ReturnsToTitleAfter(Mode, FlowStep.BattleFinished))
                ShowTitle(); // 바로가기(전투만·이벤트 전투)는 전투가 끝나면 타이틀로
            else
                Continue();
        }

        private void OnShopLeft()
        {
            if (ReturnsToTitleAfter(Mode, FlowStep.ShopLeft))
                ShowTitle();
            else
                Continue();
        }

        // 임시 자동 선택(화면이 아직 없는 단계). 단계가 바뀌지 않으면 같은 자리에서 무한 반복하지 않게 false.
        private bool RunAutoStep(AutoStep step)
        {
            var before = Run.Phase;
            try
            {
                switch (step)
                {
                    case AutoStep.EventChoice:
                        AutoChooseEventOption();
                        break;
                    case AutoStep.EventReward:
                        AutoChooseEventReward();
                        break;
                    case AutoStep.BossReward:
                        AutoContinueBossReward();
                        break;
                }
            }
            catch (InvalidOperationException error)
            {
                Debug.LogError($"GameFlow: 임시 자동 선택({step}) 실패: {error.Message}");
                return false;
            }

            if (Run.Phase == before)
            {
                Debug.LogError($"GameFlow: 임시 자동 선택({step})이 단계를 바꾸지 못했다(phase {before}).");
                return false;
            }

            return true;
        }

        private void AutoChooseEventOption()
        {
            var options = Run.CurrentEvent?.Options;
            if (options == null)
            {
                Debug.Log("임시 자동 선택: 이벤트 내용이 없어 건너뜀");
                Run.CompleteUnconfiguredEvent();
                return;
            }

            for (int index = 0; index < options.Count; index++)
            {
                if (options[index].Kind != EventOptionKind.Battle) continue;
                Debug.Log($"임시 자동 선택: 이벤트 {Run.CurrentEvent.Id}의 전투 선택지({index})");
                Run.TryChooseEventOption(index);
                return;
            }

            for (int index = 0; index < options.Count; index++)
            {
                Debug.Log($"임시 자동 선택: 이벤트 {Run.CurrentEvent.Id}의 교환 선택지({index})");
                if (Run.TryChooseEventOption(index)) return;
            }
        }

        private void AutoChooseEventReward()
        {
            if (Run.EventCardChoices.Count > 0)
            {
                Debug.Log($"임시 자동 선택: 이벤트 보상 카드 0번({Run.EventCardChoices[0].Id})");
                Run.ChooseEventCard(0);
                return;
            }

            if (Run.EventModificationChoices.Count == 0)
                throw new InvalidOperationException("The event reward offers neither cards nor modifications.");

            foreach (var target in Run.GetEventModificationTargets(0))
            {
                Debug.Log($"임시 자동 선택: 이벤트 개조 0번 상품(주사위 {target.DieIndex}, 면 {target.FaceIndex?.ToString() ?? "-"})");
                if (Run.TryChooseEventModification(0, target.DieIndex, target.FaceIndex)) return;
            }
        }

        private void AutoContinueBossReward()
        {
            if (Run.InnovationChoices.Count == 0)
            {
                Debug.Log("임시 자동 선택: 보스 보상 이어 가기(혁신 선택지 없음)");
                Run.ContinueBossReward();
                return;
            }

            Debug.Log($"임시 자동 선택: 보스 보상 혁신 {Run.InnovationChoices[0].Id}");
            Run.ChooseInnovation(Run.InnovationChoices[0].Id);
        }

        private static T Require<T>(string sceneName) where T : UnityEngine.Object
        {
            var screen = FindAnyObjectByType<T>();
            if (screen == null)
                Debug.LogError($"GameFlow: scene '{sceneName}' has no {typeof(T).Name}.");
            return screen;
        }

        private void OnTitleMenu(TitleMenu menu)
        {
            int seed = Environment.TickCount;
            switch (menu)
            {
                case TitleMenu.NewGame:
                    StartNewRun(seed);
                    break;
                case TitleMenu.BattleOnly:
                    StartShortcut(seed, FlowMode.BattleOnly, ToFirstGeneralBattle);
                    break;
                case TitleMenu.ShopOnly:
                    StartShortcut(seed, FlowMode.ShopOnly,
                        run => ToFirstGeneralBattle(run) && WinFirstBattleForShop(run, LeverageTenths));
                    break;
                case TitleMenu.EventBattle:
                    StartShortcut(seed, FlowMode.EventBattle, ToFirstEventBattle);
                    break;
                case TitleMenu.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        // 확인용 바로가기: 실제 런을 코어 명령으로 그 지점까지 진행한다(화면이 규칙을 건너뛰지 않음).
        private bool TryStartShortcutRun(int seed, FlowMode mode, Func<RunProgression, bool> advance)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                var run = CreateRun(seed + attempt);
                if (!advance(run)) continue;
                Run = run;
                Mode = mode;
                bossShown = false;
                return true;
            }

            Debug.LogError("GameFlow: no seed reached the requested shortcut.");
            return false;
        }

        private void StartShortcut(int seed, FlowMode mode, Func<RunProgression, bool> advance)
        {
            if (TryStartShortcutRun(seed, mode, advance))
                Continue();
        }

        private static void FlipToThree(RunProgression run)
        {
            while (run.CanFlipNode)
                run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
        }

        private static bool EnterFirstChapter(RunProgression run)
        {
            run.SelectChapter(run.AvailableChapters[0]);
            run.ConfirmNodePreview();
            FlipToThree(run);
            return true;
        }

        private static bool ToFirstGeneralBattle(RunProgression run)
        {
            EnterFirstChapter(run);
            var general = run.AvailableNodes.Where(node => node.Kind == NodeKind.GeneralBattle).ToArray();
            if (general.Length == 0) return false;
            run.SelectNode(general[0].Id);
            return true;
        }

        private static bool WinFirstBattleForShop(RunProgression run, int leverageTenths)
        {
            run.StartBattle(leverageTenths);
            for (int step = 0; step < 60 && run.Battle.Status == BattleStatus.Ongoing; step++)
            {
                if (run.Battle.Hand.Count == 0) run.Pass();
                else run.PlayCard(0);
            }

            if (run.Battle.Status != BattleStatus.Won) return false;
            run.CompleteBattle();
            return run.Phase == RunPhase.Shop;
        }

        private static bool ToFirstEventBattle(RunProgression run)
        {
            EnterFirstChapter(run);
            var eventNode = run.AvailableNodes.Where(node => node.Kind == NodeKind.Event).ToArray();
            if (eventNode.Length == 0) return false;
            run.SelectNode(eventNode[0].Id);
            var options = run.CurrentEvent?.Options;
            if (options == null) return false;
            for (int index = 0; index < options.Count; index++)
            {
                if (options[index].Kind == EventOptionKind.Battle)
                    return run.TryChooseEventOption(index) && run.Phase == RunPhase.Battle;
            }

            return false;
        }
    }
}
