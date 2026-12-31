using System;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Presentation.Battle;
using Game.Presentation.Flow;
using Game.Presentation.Progression;
using Game.Presentation.Shop;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    /// <summary>
    /// 챕터 선택 → 노드 선택 → 전투 → 상점 → … → 보스 미리보기. Bootstrap·빌드 목록 없이 에디터 Play에서 ChapterNode 씬을 열고,
    /// 화면이 끝날 때마다 <see cref="GameFlow.SceneFor(RunPhase, bool, bool)"/>와 같은 규칙으로 다음 씬을 이어 연다.
    /// GameFlow는 Bootstrap 씬으로 시작했을 때만 켜지므로(StartFromBootstrap) 이 미리보기와 겹치지 않는다.
    /// </summary>
    [InitializeOnLoad, NoAutoStaticsCleanup]
    public static class ChapterPreviewMenu
    {
        private const string PendingPreview = "CardCircus.ChapterPreview.Pending";
        private const string ScenePathFormat = "Assets/0.Scenes/{0}.unity";
        private const string MenuPath = "CardCircus/Preview Chapter Select";
        private const int Seed = 41;
        private const int LeverageTenths = 10;

        // GameFlow와 같은 규칙: 이번 보스의 진입 연출(ChapterNode 씬)을 이미 열었는가. 전투를 시작하면 지운다.
        private static bool bossShown;

        static ChapterPreviewMenu() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        private static string PathOf(string sceneName) => string.Format(ScenePathFormat, sceneName);

        [MenuItem(MenuPath, true)]
        private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            if (!CanOpen() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(PathOf(GameFlow.ChapterNodeScene));
            SessionState.SetBool(PendingPreview, true);
            SessionState.SetBool(GameFlow.PreviewActiveSessionKey, true); // 자동 흐름(GameFlow)이 이 Play에 끼어들지 않게
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(PendingPreview);
                SessionState.EraseBool(GameFlow.PreviewActiveSessionKey);
            }
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingPreview, false))
                return;

            SessionState.EraseBool(PendingPreview);
            bossShown = false;
            string chapterNodePath = PathOf(GameFlow.ChapterNodeScene);
            var run = GameFlow.CreateRun(Seed);
            if (SceneManager.GetActiveScene().path != chapterNodePath)
            {
                LoadScene(chapterNodePath, () => ShowChapterNode(run));
                return;
            }

            ShowChapterNode(run);
        }

        // 지금 RunPhase에 맞는 씬을 연다(GameFlow.Continue와 같은 규칙). 씬 파일이 아직 없는 단계는 알리고 멈춘다.
        private static void Continue(RunProgression run)
        {
            bool bossNext = run.IsBossNext;
            string sceneName = GameFlow.SceneFor(run.Phase, bossNext, bossShown);
            if (bossNext && sceneName == GameFlow.ChapterNodeScene)
                bossShown = true; // 다음 Continue는 전투로(같은 씬을 다시 열지 않는다)

            string path = PathOf(sceneName);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null || sceneName == GameFlow.TitleScene)
            {
                Debug.Log($"ChapterPreview: stops at phase {run.Phase} (scene '{sceneName}' is not part of this preview).");
                return;
            }

            switch (sceneName)
            {
                case GameFlow.ChapterNodeScene:
                    LoadScene(path, () => ShowChapterNode(run));
                    break;
                case GameFlow.BattleScene:
                    LoadScene(path, () => ShowBattle(run));
                    break;
                case GameFlow.ShopScene:
                    LoadScene(path, () => ShowShop(run));
                    break;
                default:
                    Debug.Log($"ChapterPreview: stops at phase {run.Phase} (no screen hookup for '{sceneName}').");
                    break;
            }
        }

        private static void ShowChapterNode(RunProgression run) =>
            UnityEngine.Object.FindAnyObjectByType<ChapterNodeScreen>().Initialize(run, () => Continue(run));

        private static void ShowBattle(RunProgression run)
        {
            bossShown = false;
            if (run.Phase == RunPhase.BattleReady)
                run.StartBattle(LeverageTenths); // 이벤트 전투는 이미 시작돼 있다
            UnityEngine.Object.FindAnyObjectByType<BattleScreen>().Initialize(run, status => FinishBattle(run, status));
        }

        private static void FinishBattle(RunProgression run, BattleStatus status)
        {
            run.CompleteBattle(); // 상점·엘리트 공개·보스 보상·사망 중 다음 단계는 코어가 정한다
            Continue(run);
        }

        private static void ShowShop(RunProgression run) =>
            UnityEngine.Object.FindAnyObjectByType<ShopScreen>()
                .Initialize(run, Camera.main, new InputSystemShopPointer(), () => Continue(run));

        private static void LoadScene(string path, Action initialize)
        {
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.path != path)
                    return;
                SceneManager.sceneLoaded -= OnLoaded;
                initialize();
            }

            SceneManager.sceneLoaded += OnLoaded;
            try
            {
                EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            }
            catch
            {
                SceneManager.sceneLoaded -= OnLoaded;
                throw;
            }
        }
    }
}
