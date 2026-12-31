using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Shop;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    // 이벤트 보상(카드 3택·주사위 변형)의 코어 규칙. Resources가 필요 없어 헤드리스로 돈다(T105 W3이 EventRulesTests에서 옮김).
    public sealed class EventRewardsTests
    {
        [Test]
        public void CardRewardUsesShopWeightsAndStrongRewardReplacesOneChoiceIfNeeded()
        {
            var normal = new CardDefinition("normal", CardTier.Normal, 3, 6, true, new[] { TestCards.A(1) });
            var strong = new CardDefinition("strong", CardTier.Strong, 4, 10, true, new[] { TestCards.A(1) });
            // 카탈로그에는 기본 카드도 있지만 상점·이벤트 카드 보상에는 나오지 않는다(T104).
            var cards = ShopCardSettings.FromCatalog(3, 6, 10, new[] { TestCards.C10000(), normal, TestCards.C10100(), strong }, 80, 20);
            var standardDraws = new ScriptedDrawRandom((100, 79), (1, 0), (100, 80), (1, 0), (100, 99), (1, 0));
            var guaranteedDraws = new ScriptedDrawRandom((100, 0), (1, 0), (100, 0), (1, 0), (100, 0), (1, 0),
                (1, 0), (3, 1));

            Assert.That(EventRewards.DrawCards(cards, 3, false, standardDraws).Select(card => card.Id),
                Is.EqualTo(new[] { "normal", "strong", "strong" }));
            Assert.That(EventRewards.DrawCards(cards, 3, true, guaranteedDraws).Select(card => card.Id),
                Is.EqualTo(new[] { "normal", "strong", "normal" }));
            Assert.That(standardDraws.Remaining + guaranteedDraws.Remaining, Is.EqualTo(0));
            Assert.That(EventRewards.DrawCards(null, 3, true, new ScriptedDrawRandom()), Is.Empty);
        }

        [Test]
        public void ModificationRewardsExcludeUnavailableAndOutOfTierProductsAndApplyToTheChosenFace()
        {
            var direct = new ShopProduct(52, ShopTier.Medium);
            var settings = new ShopSettings(1, 1, 0, 3, 1, 1, new[] { new ShopProduct(1, ShopTier.Low),
                new ShopProduct(9, ShopTier.Medium), direct, new ShopProduct(57, ShopTier.Rare),
                new ShopProduct(60, ShopTier.Special) }, new[] { 2, 4, 6, 8, 6 }, new[] { 92, 3, 5 },
                new[] { new[] { 60, 30, 10 } });
            var dice = Enumerable.Repeat(new SixSidedDie(3, 3, 3, 4, 4, 4), 4).ToArray();

            var choices = EventRewards.DrawModifications(settings, dice, 3, new Random(15));
            Assert.That(choices.Select(product => product.Id), Is.EquivalentTo(new[] { 9, 52 }));
            var targets = EventRewards.GetModificationTargets(direct, dice);
            Assert.That(targets.Count, Is.EqualTo(24));
            Assert.That(targets.Any(target => target.DieIndex == 2 && target.FaceIndex == 5), Is.True);
            Assert.That(EventRewards.TryApplyModification(direct, dice, 2, null, new ScriptedDrawRandom(), out var unchanged),
                Is.False);
            Assert.That(unchanged, Is.SameAs(dice));
            Assert.That(EventRewards.TryApplyModification(direct, dice, 2, 5, new ScriptedDrawRandom(), out var applied),
                Is.True);
            Assert.That(applied[2].Total - dice[2].Total == 3, Is.True);
            Assert.That(applied[2][5] == 7, Is.True);
            Assert.That(applied.Where((die, index) => index != 2).All(die => ReferenceEquals(die, dice[0])), Is.True);
        }

        private sealed class ScriptedDrawRandom : Random
        {
            private readonly Queue<(int Max, int Draw)> draws;

            public ScriptedDrawRandom(params (int Max, int Draw)[] draws) =>
                this.draws = new Queue<(int Max, int Draw)>(draws);

            public int Remaining => draws.Count;

            public override int Next(int maxValue)
            {
                var draw = draws.Dequeue();
                Assert.That(maxValue, Is.EqualTo(draw.Max));
                return draw.Draw;
            }
        }
    }
}
