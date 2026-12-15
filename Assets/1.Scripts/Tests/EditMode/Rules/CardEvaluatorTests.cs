using System;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class CardEvaluatorTests
    {
        [Test]
        public void ReservedAndSelfModifiersRespectDieOrderAndRuleOrderAndEachHitFloorsSeparately()
        {
            var hit = new CardHit(3, 4);
            var card = new CardDefinition("order", 3, new[]
            {
                new CardStep(1, new[]
                {
                    new CardDiceRule(1, "always", 0, CardDiceTarget.Die(2), "add", 1),
                    new CardDiceRule(1, "odd", 0, CardDiceTarget.Die(2), "mul", 2),
                    new CardDiceRule(1, "always", 0, CardDiceTarget.Self, "add", 1),
                    new CardDiceRule(1, "even", 0, CardDiceTarget.Die(3), "add", 3)
                }),
                new CardStep(2, new[]
                {
                    new CardDiceRule(2, "ge", 6, CardDiceTarget.Self, "add", 1),
                    new CardDiceRule(2, "odd", 0, CardDiceTarget.Self, "mul", 2),
                    new CardDiceRule(2, "even", 0, CardDiceTarget.AllFollowing, "mul", 2)
                }, hit),
                new CardStep(3, new[]
                {
                    new CardDiceRule(3, "le", 8, CardDiceTarget.Self, "add", 1),
                    new CardDiceRule(3, "odd", 0, CardDiceTarget.Die(4), "add", 3)
                }),
                new CardStep(4, new[] { new CardDiceRule(4, "always", 0, CardDiceTarget.AllFollowing, "mul", 9) }, hit)
            });

            var resolution = CardEvaluator.Evaluate(card, new BigInteger[] { 3, 2, 1, 1 });

            // 1번 3: 2번 예약 +1, ×2, 자신 +1 → 4(짝수라 3번 예약 +3). 2번 2 → (2+1)×2=6 → 7 → 14(짝수라 3·4번 예약 ×2).
            // 3번 1 → +3 → ×2 = 8 → 9(홀수라 4번 예약 +3). 4번 1 → ×2 → +3 = 5(뒤 주사위 없음).
            Assert.That(resolution.RawRolls, Is.EqualTo(new BigInteger[] { 3, 2, 1, 1 }));
            Assert.That(resolution.AdjustedRolls, Is.EqualTo(new BigInteger[] { 4, 14, 9, 5 }));
            // 타격마다 내림: 14 × 3/4 = 10.5 → 10, 5 × 3/4 = 3.75 → 3 (합 후 내림이면 14).
            Assert.That(resolution.Hits.Select(result => result.DieNumber), Is.EqualTo(new[] { 2, 4 }));
            Assert.That(resolution.Hits.Select(result => result.Face), Is.EqualTo(new BigInteger[] { 14, 5 }));
            Assert.That(resolution.Hits.Select(result => result.Damage), Is.EqualTo(new BigInteger[] { 10, 3 }));
            Assert.That(resolution.Damage, Is.EqualTo(new BigInteger(13)));
            Assert.That(resolution.StoppedEarly, Is.False);
        }

        [Test]
        public void TargetsOutsideTheCardDiceCountAreIgnoredAndOnlyKRollsAreAccepted()
        {
            var card = new CardDefinition("short", 3, new[]
            {
                new CardStep(1, new[]
                {
                    new CardDiceRule(1, "always", 0, CardDiceTarget.AllFollowing, "add", 10),
                    new CardDiceRule(1, "always", 0, CardDiceTarget.Die(4), "add", 100)
                }),
                new CardStep(2, hit: CardHit.Full)
            });

            Assert.That(card.DiceCount, Is.EqualTo(2));
            var resolution = CardEvaluator.Evaluate(card, new BigInteger[] { 1, 1 });
            Assert.That(resolution.AdjustedRolls, Is.EqualTo(new BigInteger[] { 1, 11 }));
            Assert.That(resolution.Damage, Is.EqualTo(new BigInteger(11)));
            Assert.Throws<ArgumentException>(() => CardEvaluator.Evaluate(card, new BigInteger[] { 1, 1, 1, 1 }));
        }

        [Test]
        public void FloorIsExactForUnboundedDicePerHit()
        {
            BigInteger largeFace = BigInteger.Pow(10, 100);
            var hit = new CardHit(3, 5);
            var card = new CardDefinition("floor", 3, new[]
            {
                new CardStep(1, hit: hit), new CardStep(2), new CardStep(3), new CardStep(4, hit: hit)
            });

            var resolution = CardEvaluator.Evaluate(card, new[] { largeFace, 0, 0, 3 });

            Assert.That(resolution.Hits.Select(result => result.Damage), Is.EqualTo(new[] { largeFace * 3 / 5, BigInteger.One }));
            Assert.That(resolution.Damage, Is.EqualTo(largeFace * 3 / 5 + 1));
        }

        [Test]
        public void HitBonusIsAddedToTheHitDamage()
        {
            var basic = new CardDefinition("basic", 3, new[] { new CardStep(1, hit: CardHit.Full) });
            var resolution = CardEvaluator.Evaluate(basic, new BigInteger[] { 5 }, hitBonus: 4);

            Assert.That(resolution.Hits.Single().Face, Is.EqualTo(new BigInteger(5)));
            Assert.That(resolution.Hits.Single().Damage, Is.EqualTo(new BigInteger(9)));
            Assert.That(resolution.Damage, Is.EqualTo(new BigInteger(9)));
        }

        [Test]
        public void ExtraConditionsAndOperationsUseTheSameResolutionPipeline()
        {
            var registry = CardRuleRegistry.CreateStandard();
            registry.RegisterCondition("eq", (face, value) => face == value);
            registry.RegisterOperation("square", (face, _) => face * face);
            var card = new CardDefinition("extension", 3, new[]
            {
                new CardStep(1, new[] { new CardDiceRule(1, "even", 0, CardDiceTarget.Die(2), "add", 1, registry) }),
                new CardStep(2, new[] { new CardDiceRule(2, "eq", 4, CardDiceTarget.Self, "square", 0, registry) },
                    CardHit.Full)
            });

            var resolution = CardEvaluator.Evaluate(card, new BigInteger[] { 0, 3 });

            Assert.That(resolution.Damage, Is.EqualTo(new BigInteger(16)));
        }

        [Test]
        public void StepsMustRunFromDieOneInOrderAndRulesMustBelongToTheirStep()
        {
            Assert.Throws<ArgumentException>(() => new CardDefinition("gap", 3, new[] { new CardStep(2, hit: CardHit.Full) }));
            Assert.Throws<ArgumentException>(() => new CardStep(2,
                new[] { new CardDiceRule(1, "always", 0, CardDiceTarget.Self, "add", 1) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CardHit(1, 0));
            Assert.That(new CardDefinition("unsupported", 3).HasEffect, Is.False);
        }

        [Test]
        public void DisplaySummaryListsHitDiceWithTheirSharedFactorOnly()
        {
            var shared = new CardDefinition("shared", 4, new[]
            {
                new CardStep(1), new CardStep(2, hit: new CardHit(75, 100)),
                new CardStep(3), new CardStep(4, hit: new CardHit(3, 4))
            });
            var mixed = new CardDefinition("mixed", 4, new[]
            {
                new CardStep(1, hit: CardHit.Full), new CardStep(2, hit: new CardHit(1, 2))
            });

            Assert.That(shared.Damage.Dice, Is.EqualTo(new[] { 2, 4 }));
            Assert.That(shared.Damage.Numerator, Is.EqualTo(new BigInteger(3)));
            Assert.That(shared.Damage.Denominator, Is.EqualTo(new BigInteger(4)));
            Assert.That(mixed.Damage, Is.Null);
            Assert.That(new CardDefinition("prep-only", 3, new[] { new CardStep(1) }).Damage, Is.Null);
        }
    }
}
