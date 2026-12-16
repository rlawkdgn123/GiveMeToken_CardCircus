using System;
using System.Linq;
using Game.App.Runs;
using Game.Presentation.Flow;
using NUnit.Framework;
using UnityEditor;

namespace Game.Project.Tests
{
    // N39 씬 흐름: 챕터 선택 → 노드 선택 → 전투(이벤트) → 상점 → 노드 선택 … → 보스 → 챕터 선택.
    public sealed class GameFlowTests
    {
        [TestCase(RunPhase.ChapterSelect, GameFlow.ChapterNodeScene)]
        [TestCase(RunPhase.NodePreview, GameFlow.ChapterNodeScene)]
        [TestCase(RunPhase.NodeSelect, GameFlow.ChapterNodeScene)]
        [TestCase(RunPhase.ElitePreview, GameFlow.ChapterNodeScene)]
        [TestCase(RunPhase.BattleReady, GameFlow.BattleScene)]
        [TestCase(RunPhase.Battle, GameFlow.BattleScene)]
        [TestCase(RunPhase.Shop, GameFlow.ShopScene)]
        [TestCase(RunPhase.Event, GameFlow.EventScene)]
        [TestCase(RunPhase.EventReward, GameFlow.EventScene)]
        [TestCase(RunPhase.BossReward, GameFlow.BossRewardScene)]
        [TestCase(RunPhase.Cleared, GameFlow.TitleScene)]
        [TestCase(RunPhase.Dead, GameFlow.TitleScene)]
        public void EveryRunPhaseOpensItsScene(RunPhase phase, string scene)
        {
            Assert.That(GameFlow.SceneFor(phase), Is.EqualTo(scene));
        }

        [Test]
        public void EveryRunPhaseIsMapped()
        {
            foreach (RunPhase phase in Enum.GetValues(typeof(RunPhase)))
                Assert.DoesNotThrow(() => GameFlow.SceneFor(phase), phase.ToString());
        }

        // 보스 진입 연출(메모 3절 NodeSelect.Boss): 보스 차례 첫 Continue는 챕터 노드 씬, 보여 준 뒤에는 전투 씬.
        [TestCase(true, false, GameFlow.ChapterNodeScene)]
        [TestCase(true, true, GameFlow.BattleScene)]
        [TestCase(false, false, GameFlow.BattleScene)]
        [TestCase(false, true, GameFlow.BattleScene)]
        public void BattleReadyOpensTheBossEntranceBeforeTheBossBattle(bool bossNext, bool bossShown, string scene)
        {
            Assert.That(GameFlow.SceneFor(RunPhase.BattleReady, bossNext, bossShown), Is.EqualTo(scene));
        }

        // 보스 연출은 BattleReady·보스일 때만 끼어든다. 다른 단계는 기존 SceneFor(RunPhase)와 같다(엘리트 흐름 포함).
        [Test]
        public void BossEntranceFlagsDoNotChangeOtherPhases()
        {
            foreach (RunPhase phase in Enum.GetValues(typeof(RunPhase)))
            {
                if (phase == RunPhase.BattleReady) continue;
                foreach (bool bossNext in new[] { false, true })
                foreach (bool bossShown in new[] { false, true })
                    Assert.That(GameFlow.SceneFor(phase, bossNext, bossShown), Is.EqualTo(GameFlow.SceneFor(phase)), $"{phase} {bossNext} {bossShown}");
            }
        }

        // 엘리트: ElitePreview → ChapterNode(화면이 확정 → 코어가 Shop) → Shop.
        [Test]
        public void ElitePreviewKeepsItsChapterNodeThenShopFlow()
        {
            Assert.That(GameFlow.SceneFor(RunPhase.ElitePreview, false, false), Is.EqualTo(GameFlow.ChapterNodeScene));
            Assert.That(GameFlow.SceneFor(RunPhase.Shop, false, false), Is.EqualTo(GameFlow.ShopScene));
        }

        // 연출을 한 번 열면 표시 상태가 서는 두 단계 흐름이 같은 씬을 다시 열지 않는다.
        [Test]
        public void BossEntranceOpensEachSceneOnceAndEndsInBattle()
        {
            bool shown = false;
            var first = GameFlow.SceneFor(RunPhase.BattleReady, bossNext: true, bossShown: shown);
            shown = first == GameFlow.ChapterNodeScene;
            var second = GameFlow.SceneFor(RunPhase.BattleReady, bossNext: true, bossShown: shown);
            Assert.That(first, Is.EqualTo(GameFlow.ChapterNodeScene));
            Assert.That(second, Is.EqualTo(GameFlow.BattleScene));
        }

        // 바로가기 모드의 끝: 전투만·이벤트 전투는 전투가 끝나면, 상점만은 상점을 나가면 타이틀. 새 게임만 런 끝까지.
        [TestCase(FlowMode.FullRun, FlowStep.BattleFinished, false)]
        [TestCase(FlowMode.FullRun, FlowStep.ShopLeft, false)]
        [TestCase(FlowMode.BattleOnly, FlowStep.BattleFinished, true)]
        [TestCase(FlowMode.BattleOnly, FlowStep.ShopLeft, false)]
        [TestCase(FlowMode.ShopOnly, FlowStep.BattleFinished, false)]
        [TestCase(FlowMode.ShopOnly, FlowStep.ShopLeft, true)]
        [TestCase(FlowMode.EventBattle, FlowStep.BattleFinished, true)]
        [TestCase(FlowMode.EventBattle, FlowStep.ShopLeft, false)]
        public void ShortcutModesReturnToTheTitleWhenTheirPointIsDone(FlowMode mode, FlowStep step, bool toTitle)
        {
            Assert.That(GameFlow.ReturnsToTitleAfter(mode, step), Is.EqualTo(toTitle));
        }

        // 임시 자동 선택: 화면(씬)이 없는 Event·EventReward·BossReward 단계만 자동, 씬이 있으면 그 화면을 쓴다.
        [TestCase(RunPhase.Event, false, false, AutoStep.EventChoice)]
        [TestCase(RunPhase.Event, true, false, AutoStep.None)]
        [TestCase(RunPhase.EventReward, false, false, AutoStep.EventReward)]
        [TestCase(RunPhase.EventReward, true, false, AutoStep.None)]
        [TestCase(RunPhase.BossReward, false, false, AutoStep.BossReward)]
        [TestCase(RunPhase.BossReward, false, true, AutoStep.None)]
        [TestCase(RunPhase.BossReward, true, false, AutoStep.BossReward)]
        public void ScreenlessPhasesAreSkippedAutomatically(RunPhase phase, bool eventScene, bool bossRewardScene, AutoStep expected)
        {
            Assert.That(GameFlow.AutoStepFor(phase, eventScene, bossRewardScene), Is.EqualTo(expected));
        }

        // T114: 화면 없는 단계는 조용히 건너뛰지 않는다. 전투 선택지가 있는 이벤트만 안내 한 줄로 고르고,
        // 없으면 「이벤트 화면 미연결」 안내 + 계속(→ 타이틀), 보상은 적용 전에 보여 주고 확인을 기다린다.
        [TestCase(AutoStep.None, false, TemporaryHandling.None)]
        [TestCase(AutoStep.None, true, TemporaryHandling.None)]
        [TestCase(AutoStep.EventChoice, true, TemporaryHandling.AutoPickBattle)]
        [TestCase(AutoStep.EventChoice, false, TemporaryHandling.AnnounceThenTitle)]
        [TestCase(AutoStep.EventReward, false, TemporaryHandling.ConfirmThenApply)]
        [TestCase(AutoStep.EventReward, true, TemporaryHandling.ConfirmThenApply)]
        [TestCase(AutoStep.BossReward, false, TemporaryHandling.ConfirmThenApply)]
        public void ScreenlessStepsAnnounceOrWaitForConfirmation(AutoStep step, bool eventHasBattleOption, TemporaryHandling expected)
        {
            Assert.That(GameFlow.TemporaryHandlingFor(step, eventHasBattleOption), Is.EqualTo(expected));
        }

        // 화면이 없다고 판단된 모든 단계는 반드시 안내·확인·명시적 선택 중 하나로 처리된다(조용한 건너뛰기 없음).
        [Test]
        public void EveryScreenlessStepHasAVisibleHandling()
        {
            foreach (AutoStep step in Enum.GetValues(typeof(AutoStep)))
            {
                if (step == AutoStep.None) continue;
                foreach (bool battle in new[] { false, true })
                    Assert.That(GameFlow.TemporaryHandlingFor(step, battle), Is.Not.EqualTo(TemporaryHandling.None), $"{step} {battle}");
            }
        }

        [Test]
        public void PhasesWithAScreenAreNeverAutoSkipped()
        {
            foreach (RunPhase phase in Enum.GetValues(typeof(RunPhase)))
            {
                if (phase == RunPhase.Event || phase == RunPhase.EventReward || phase == RunPhase.BossReward) continue;
                Assert.That(GameFlow.AutoStepFor(phase, false, false), Is.EqualTo(AutoStep.None), phase.ToString());
            }
        }

        // 씬 파일이 있는 화면은 빌드 목록에 들어 있어야 흐름이 연다(이벤트·보스 보상 씬은 아직 없음).
        [TestCase(GameFlow.BootstrapScene)]
        [TestCase(GameFlow.TitleScene)]
        [TestCase(GameFlow.ChapterNodeScene)]
        [TestCase(GameFlow.BattleScene)]
        [TestCase(GameFlow.ShopScene)]
        public void FlowScenesAreInTheBuildList(string scene)
        {
            Assert.That(EditorBuildSettings.scenes.Any(entry => entry.enabled &&
                entry.path == $"Assets/0.Scenes/{scene}.unity"), Is.True, scene);
        }
    }
}
