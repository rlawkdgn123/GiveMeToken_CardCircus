using Game.Core.Combat;
using Game.Core.Shop;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>상점 카드 제거 데이터 값(Resources, Unity 에디터 테스트 전용). 코어 규칙은 CardRemovalTests.</summary>
    public sealed class CardRemovalDataTests
    {
        [Test]
        public void DefaultShopDataCarriesTheT76Constants()
        {
            var removal = SimulationDataLoader.LoadDefault().Settings.Shop.CardRemoval;
            Assert.That(removal, Is.Not.Null);
            Assert.That(removal.BasePrice, Is.EqualTo(4));
            Assert.That(removal.PriceStep, Is.EqualTo(2));
            Assert.That(removal.MinimumDeckSize, Is.EqualTo(5));
            // D-002·토론 15-4: 하한 = 시작 손패 + 1(BattleSetup.MinimumDeckSize). 4장 손패면 최소 덱 5.
            Assert.That(removal.MinimumDeckSize,
                Is.GreaterThanOrEqualTo(BattleSetup.MinimumDeckSize(CombatDataLoader.LoadDefault().BattleSetup.OpeningHandCount)));
        }

        [Test]
        public void TheLoaderRejectsAMinimumDeckBelowTheOpeningHandPlusOne()
        {
            // 최소 덱 4(= 시작 손패)는 거부, 5(= 손패 + 1)는 허용. 하한 계산은 BattleSetup.MinimumDeckSize 한 곳이다.
            var text = UnityEngine.Resources.Load<UnityEngine.TextAsset>("CardCircus/ShopSimulation").text;
            Assert.That(text, Does.Contain("\"minimumDeckSize\": 5"));
            var four = new UnityEngine.TextAsset(text.Replace("\"minimumDeckSize\": 5", "\"minimumDeckSize\": 4"));
            four.name = "min-deck-4";
            Assert.Throws<System.IO.InvalidDataException>(() => SimulationDataLoader.Load(four));
            Assert.That(SimulationDataLoader.Load(new UnityEngine.TextAsset(text)).Settings.Shop.CardRemoval.MinimumDeckSize, Is.EqualTo(5));
        }

        [Test]
        public void TheStartingDeckHasNothingRemovableAndEveryShopCardIsRemovable()
        {
            var combat = CombatDataLoader.LoadDefault();
            Assert.That(CardRemoval.HasRemovable(combat.CreateStartingDeck()), Is.False);
            foreach (var card in combat.Cards)
                Assert.That(card.Removable, Is.EqualTo(!card.IsBasic), card.Id);
        }
    }
}
