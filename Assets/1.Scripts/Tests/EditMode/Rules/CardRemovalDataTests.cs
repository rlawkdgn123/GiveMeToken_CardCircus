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
            Assert.That(removal.MinimumDeckSize, Is.EqualTo(4));
            Assert.That(removal.MinimumDeckSize, Is.GreaterThanOrEqualTo(CombatDataLoader.LoadDefault().BattleSetup.OpeningHandCount));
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
