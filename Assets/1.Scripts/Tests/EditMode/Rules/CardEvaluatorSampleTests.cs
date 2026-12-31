using System;
using Game.Core.Combat;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    /// <summary>
    /// CARD_SET_1 3절 기대값(독립 모형, 노업글 면 1~6, 적 방어도 0·카드 전 방어도 0, 적은 죽지 않음)과 평가기의 표본 평균을 대조한다.
    /// 시드 고정, 표본 200000회(표준오차 약 0.01~0.02라 0.1 허용 오차를 충분히 보장한다).
    /// 103종 전체 대조는 W2의 카드 JSON이 나오면 CardCatalogSampleTests로 추가한다.
    /// </summary>
    public sealed class CardEvaluatorSampleTests
    {
        private const int Samples = 200000;
        private const double Tolerance = 0.1;

        private static (double damage, double block) Measure(CardDefinition card, int seed)
        {
            var random = new Random(seed);
            double damage = 0, block = 0;
            for (int index = 0; index < Samples; index++)
            {
                var side = new TestSide(random);
                var result = CardEvaluator.Resolve(card, side);
                damage += (double)result.DamageDealt;
                block += (double)side.OwnBlock;
            }

            return (damage / Samples, block / Samples);
        }

        private static void Check(CardDefinition card, double expectedDamage, double expectedBlock)
        {
            var (damage, block) = Measure(card, 20261216);
            Assert.That(damage, Is.EqualTo(expectedDamage).Within(Tolerance), $"{card.Id} 피해");
            Assert.That(block, Is.EqualTo(expectedBlock).Within(Tolerance), $"{card.Id} 방어도");
        }

        [Test] public void Card10002() => Check(C10002(), 10.5, 0.0);
        [Test] public void Card10004() => Check(C10004(), 4.2, 0.0);
        [Test] public void Card10007() => Check(C10007(), 6.5, 2.0);
        [Test] public void Card10009() => Check(C10009(), 15.0, 0.0);
        [Test] public void Card10102() => Check(C10102(), 0.0, 6.4);
        [Test] public void Card20007() => Check(C20007(), 9.5, 0.0);
        [Test] public void Card20206() => Check(C20206(), 6.7, 5.0);
        [Test] public void Card30601() => Check(C30601(), 6.4, 7.0);
        [Test] public void Card30602() => Check(C30602(), 10.5, 0.0);
        [Test] public void Card30607() => Check(C30607(), 6.0, 7.0);
        [Test] public void Card40004() => Check(C40004(), 3.5, 0.0);
        [Test] public void Card40801() => Check(C40801(), 10.3, 3.5);
        [Test] public void Card41401() => Check(C41401(), 4.5, 10.5);
        [Test] public void Card41402() => Check(C41402(), 5.5, 10.5);
        [Test] public void Card41201() => Check(C41201(), 9.0, 7.0);
        [Test] public void Card40102() => Check(C40102(), 10.5, 14.0);
    }
}
