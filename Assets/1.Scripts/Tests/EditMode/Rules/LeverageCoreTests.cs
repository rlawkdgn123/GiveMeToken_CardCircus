using System;
using System.Linq;
using System.Numerics;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Rules.Tests;
using Game.Core.Dice;
using Game.Core.Progression;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Project.Tests
{
    // 레버리지 고르기 간판(ART_BIBLE 6.12)이 읽는 코어 값: 범위·간격, 대기 적 기준 승리 보상 미리보기.
    public sealed class LeverageCoreTests
    {
        [Test]
        public void RangeAndStepAreTheCombatRulesValues()
        {
            var run = NewRun(manpower: 4);
            Assert.That(run.LeverageMinimumTenths, Is.EqualTo(10));
            Assert.That(run.LeverageMaximumTenths, Is.EqualTo(50));
            Assert.That(run.LeverageStepTenths, Is.EqualTo(1));
        }

        [Test]
        public void PreviewIsOnlyAvailableBeforeTheBattleStartsAndForValidLeverage()
        {
            var run = NewRun(manpower: 4);
            Assert.That(run.PreviewVictoryReward(20, false), Is.Null, "chapter select");
            EnterGeneralBattle(run);
            Assert.That(run.Phase, Is.EqualTo(RunPhase.BattleReady));
            Assert.That(run.PreviewVictoryReward(20, false), Is.Not.Null);
            Assert.That(run.PreviewVictoryReward(9, false), Is.Null, "below the minimum");
            Assert.That(run.PreviewVictoryReward(51, true), Is.Null, "above the maximum");
            Assert.That(run.PreviewRewardFactorThousandths(20), Is.EqualTo(2000), "this fixture pays the full leverage");
            Assert.That(run.PreviewRewardFactorThousandths(51), Is.Null, "above the maximum");

            run.StartBattle(20);
            Assert.That(run.PreviewVictoryReward(20, false), Is.Null, "the battle has started");
        }

        // 메모: {0} = ceil(M × L), {1} = ceil((M + 오버킬 보상 5) × L). 같은 L·오버킬 여부로 실제 전투를 이겨 비교한다.
        [TestCase(4, 10)]
        [TestCase(4, 15)]
        [TestCase(4, 20)]
        [TestCase(4, 37)]
        [TestCase(3, 50)]
        [TestCase(3, 23)]
        public void PreviewEqualsTheRealVictoryRewardForTheSameLeverageAndOverkill(int manpower, int leverageTenths)
        {
            // 주사위 2·카드 1주사위: 한 장 피해 2. 인력 4는 두 장 2+2로 딱 맞게(오버킬 아님), 인력 3은 2+2로 넘쳐서(오버킬) 이긴다.
            bool overkill = manpower == 3;
            var run = NewRun(manpower);
            EnterGeneralBattle(run);
            var preview = run.PreviewVictoryReward(leverageTenths, overkill);

            // 메모 식을 손으로 한 번 더: ceil(M × L) 또는 ceil((M + 5) × L), L은 10분의 1 단위.
            int basis = overkill ? manpower + 5 : manpower;
            Assert.That(preview, Is.EqualTo((BigInteger?)((basis * leverageTenths + 9) / 10)));

            run.StartBattle(leverageTenths);
            while (run.Battle.Status == BattleStatus.Ongoing)
                run.PlayCard(0);

            Assert.That(run.Battle.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(run.Battle.DidOverkill, Is.EqualTo(overkill));
            Assert.That(run.Battle.VictoryReward, Is.EqualTo(preview.Value), "the board shows what the win pays");
        }

        [Test]
        public void OverkillRewardIsNeverBelowThePlainReward()
        {
            var run = NewRun(manpower: 7);
            EnterGeneralBattle(run);
            for (int leverage = run.LeverageMinimumTenths; leverage <= run.LeverageMaximumTenths; leverage += run.LeverageStepTenths)
                Assert.That(run.PreviewVictoryReward(leverage, true), Is.GreaterThan(run.PreviewVictoryReward(leverage, false)), $"L {leverage}");
        }

        // ───────────────────────── 고정 데이터 ─────────────────────────

        private static CombatRules CombatRulesOf() => new CombatRules(1000, 10, 50, 1, 5, 2);

        private static RunProgression NewRun(int manpower)
        {
            var rows = Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier => new EnemyDefinition(
                $"enemy-{tier}", 1, tier, manpower, 1, 1, new[] { 1, 1, 1, 1, 1, 1 }));
            var combat = new CombatData(CombatRulesOf(),
                new EnemyCatalog(rows, Enumerable.Repeat(EnemyTier.Easy, 5)),
                new[] { TestCards.C10000(), TestCards.C10100() },
                new BattleSetup(new[] { "10000", "10000", "10000", "10100", "10100" }, 4));
            var shop = new ShopSettings(6, 5, 1, 3, 1, 1, new[] { new ShopProduct(52, ShopTier.Medium) },
                new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 }, new[] { new[] { 60, 30, 10 } });
            var dice = Enumerable.Repeat(new SixSidedDie(2, 2, 2, 2, 2, 2), CardEvaluator.DiceCount).ToArray();
            return new RunProgression(combat, shop, dice, seed: 7);
        }

        private static void EnterGeneralBattle(RunProgression run)
        {
            run.SelectChapter(1);
            run.ConfirmNodePreview();
            while (run.CanFlipNode)
                run.FlipNode(run.AvailableNodes.First(node => !node.IsFaceUp).Id);
            run.SelectNode(run.AvailableNodes.First(node => node.IsFaceUp && node.Kind == NodeKind.GeneralBattle).Id);
        }
    }
}
