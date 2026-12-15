using System.Linq;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Progression;
using Game.Data.Combat;
using Game.Data.Events;
using Game.Data.Simulation;
using Game.Presentation.Battle;
using Game.Presentation.Shop;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    [InitializeOnLoad, NoAutoStaticsCleanup]
    public static class BattlePreviewMenu
    {
        private const string PendingPreview = "CardCircus.BattlePreview.Pending";
        private const string BattleScene = "Assets/0.Scenes/Battle.unity";
        private const string ShopScene = "Assets/0.Scenes/Shop.unity";
        private const string MenuPath = "CardCircus/Preview First Run Battle";

        static BattlePreviewMenu() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem(MenuPath, true)]
        private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            if (!CanOpen() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(BattleScene);
            SessionState.SetBool(PendingPreview, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                SessionState.EraseBool(PendingPreview);
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingPreview, false))
                return;

            SessionState.EraseBool(PendingPreview);
            if (SceneManager.GetActiveScene().path != BattleScene)
            {
                LoadScene(BattleScene, StartBattle);
                return;
            }

            StartBattle();
        }

        private static void StartBattle()
        {
            var combat = CombatDataLoader.LoadDefault();
            var shop = SimulationDataLoader.LoadDefault();
            var run = new RunProgression(combat, shop.Settings.Shop, shop.StartingDice("basic"),
                seed: 41, events: EventDataLoader.LoadDefault());
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            run.SelectNode(run.AvailableNodes.First(node => node.Kind == NodeKind.GeneralBattle).Id);
            run.StartBattle(10);

            var screen = Object.FindAnyObjectByType<BattleScreen>();
            screen.Initialize(run, status => FinishBattle(run, status));
        }

        private static void FinishBattle(RunProgression run, BattleStatus status)
        {
            run.CompleteBattle();
            if (status != BattleStatus.Won || run.Phase != RunPhase.Shop)
                return;

            LoadScene(ShopScene, () => Object.FindAnyObjectByType<ShopScreen>()
                .Initialize(run, null, new InputSystemShopPointer()));
        }

        private static void LoadScene(string path, System.Action initialize)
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
