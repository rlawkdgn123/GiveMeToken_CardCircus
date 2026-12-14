using System.Numerics;
using Game.Core.Combat;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class CardEvaluatorTests
    {
        [Test]
        public void ReservedAndSelfModifiersRespectDieOrderAndRuleOrder()
        {
            var card = new CardDefinition("order", 3, null, null, new[]
            {
                new CardDiceRule(1, "always", 0, CardDiceTarget.Die(2), "add", 1),
                new CardDiceRule(1, "odd", 0, CardDiceTarget.Die(2), "mul", 2),
                new CardDiceRule(1, "always", 0, CardDiceTarget.Self, "add", 1),
                new CardDiceRule(1, "even", 0, CardDiceTarget.Die(3), "add", 3),
                new CardDiceRule(2, "ge", 6, CardDiceTarget.Self, "add", 1),
                new CardDiceRule(2, "odd", 0, CardDiceTarget.Self, "mul", 2),
                new CardDiceRule(2, "even", 0, CardDiceTarget.AllFollowing, "mul", 2),
                new CardDiceRule(3, "le", 8, CardDiceTarget.Self, "add", 1),
                new CardDiceRule(3, "odd", 0, CardDiceTarget.Die(4), "add", 3),
                new CardDiceRule(4, "always", 0, CardDiceTarget.AllFollowing, "mul", 9)
            }, new CardDamageDefinition(new[] { 2, 4 }, 3, 4));

            var resolution = CardEvaluator.Evaluate(card, new BigInteger[] { 3, 2, 1, 1 });

            Assert.That(resolution.RawRolls, Is.EqualTo(new BigInteger[] { 3, 2, 1, 1 }));
            Assert.That(resolution.AdjustedRolls, Is.EqualTo(new BigInteger[] { 4, 14, 9, 5 }));
            Assert.That(resolution.Damage, Is.EqualTo(new BigInteger(14)));
        }

        [Test]
        public void FloorIsExactForUnboundedDice()
        {
            BigInteger largeFace = BigInteger.Pow(10, 100);
            var card = new CardDefinition("floor", 3, null, null, null,
                new CardDamageDefinition(new[] { 1, 4 }, 3, 5));

            var resolution = CardEvaluator.Evaluate(card, new[] { largeFace, 0, 0, 3 });

            Assert.That(resolution.Damage, Is.EqualTo(largeFace * 3 / 5 + 1));
        }

        [Test]
        public void ExtraConditionsAndOperationsUseTheSameResolutionPipeline()
        {
            var registry = CardRuleRegistry.CreateStandard();
            registry.RegisterCondition("eq", (face, value) => face == value);
            registry.RegisterOperation("square", (face, _) => face * face);
            var card = new CardDefinition("extension", 3, null, null, new[]
            {
                new CardDiceRule(1, "even", 0, CardDiceTarget.Die(2), "add", 1, registry),
                new CardDiceRule(2, "eq", 4, CardDiceTarget.Self, "square", 0, registry)
            }, new CardDamageDefinition(new[] { 2 }, 1, 1));

            var resolution = CardEvaluator.Evaluate(card, new BigInteger[] { 0, 3, 0, 0 });

            Assert.That(resolution.Damage, Is.EqualTo(new BigInteger(16)));
        }
    }
}
