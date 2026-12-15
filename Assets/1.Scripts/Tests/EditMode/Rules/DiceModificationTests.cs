using System;
using System.Linq;
using System.Numerics;
using Game.Core.Dice;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class DiceModificationTests
    {
        [Test]
        public void CatalogHasTheExpectedTotalChangesForAllSixtyFourProducts()
        {
            var die = new SixSidedDie(0, 1, 2, 3, 4, 6);
            int?[] totalChanges =
            {
                1, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 3, 3, 3,
                2, 4, 1, 1, 3, null, 6,
                1, 1, 2, 3, 3, 3, 3, 3,
                2, 1, 4, 3, 4, 3,
                2, 2, 3, 4, -1, 2, 4, 3,
                1, 2, 3, 4, 3,
                6, 6, 12,
                3, 5, 3, 2, 2, 3, 6
            };
            var random = new Random(8301);
            for (int index = 0; index < totalChanges.Length; index++)
            {
                int productId = index + 1;
                int? faceIndex = DiceModification.RequiresFaceSelection(productId) ? 2 : (int?)null;
                int? totalChange = totalChanges[index];

                Assert.That(DiceModification.IsEligible(productId, die), Is.EqualTo(totalChange.HasValue),
                    $"Eligibility for product {productId}");
                bool applied = DiceModification.TryApply(productId, die, faceIndex, random, out var modified);
                Assert.That(applied, Is.EqualTo(totalChange.HasValue), $"Purchase for product {productId}");
                if (!totalChange.HasValue)
                {
                    Assert.That(modified, Is.SameAs(die));
                    continue;
                }

                var expected = new BigInteger(totalChange.Value);
                Assert.That(DiceModification.ExpectedTotalChange(productId, die, faceIndex), Is.EqualTo(expected),
                    $"Expected total change for product {productId}");
                var actual = modified.Total - die.Total;
                if (productId == 18 || productId == 19 || productId == 20 || productId == 54)
                    Assert.That(actual, Is.InRange(BigInteger.One, new BigInteger(5)));
                else
                    Assert.That(actual, Is.EqualTo(expected), $"Actual total change for product {productId}");

                Assert.That(modified.Faces, Is.Ordered);
                Assert.That(modified[0].Sign, Is.GreaterThanOrEqualTo(0));
            }
        }

        [Test]
        public void ModificationUsesOriginalFaceConditionsAndDistinctDonors()
        {
            var repeated = new SixSidedDie(0, 0, 2, 2, 3, 3);
            AssertFaces(6, new SixSidedDie(1, 1, 1, 1, 1, 1), 1, 1, 1, 1, 2, 2);
            AssertFaces(26, repeated, 1, 1, 3, 3, 4, 4);
            Assert.That(DiceModification.IsEligible(27, repeated), Is.False);
            Assert.That(DiceModification.IsEligible(57, repeated), Is.False);
            Assert.That(DiceModification.IsEligible(28, new SixSidedDie(0, 0, 0, 0, 0, 1)), Is.False);
            AssertFaces(42, repeated, 0, 0, 2, 2, 2, 5);
            AssertFaces(48, repeated, 0, 0, 1, 4, 5, 5);
            AssertFaces(49, repeated, 1, 2, 2, 2, 2, 4);
            Assert.That(DiceModification.IsEligible(46, new SixSidedDie(1, 1, 1, 2, 2, 2)), Is.False);
        }

        [Test]
        public void SpecialProductsRespectTheirThresholdsAndSelectedFaceIsRequiredOnPurchase()
        {
            var random = new Random(59);
            var consecutive = new SixSidedDie(0, 1, 2, 3, 4, 5);
            Assert.That(DiceModification.IsEligible(59, consecutive), Is.False);
            Assert.That(DiceModification.IsEligible(59, new SixSidedDie(0, 0, 0, 0, 0, 14)), Is.False);
            AssertFaces(59, new SixSidedDie(0, 0, 0, 0, 0, 15), 0, 1, 2, 3, 4, 5);
            AssertFaces(59, new SixSidedDie(0, 0, 0, 0, 0, 22), 2, 3, 4, 5, 6, 7);
            Assert.That(DiceModification.IsEligible(60, new SixSidedDie(0, 0, 0, 0, 0, 1)), Is.False);
            AssertFaces(60, new SixSidedDie(0, 0, 0, 0, 0, 2), 0, 1, 1, 1, 1, 1);
            Assert.That(DiceModification.IsEligible(50, consecutive), Is.True);
            Assert.That(DiceModification.TryApply(50, consecutive, null, random, out _), Is.False);
            Assert.That(DiceModification.TryApply(50, consecutive, 6, random, out _), Is.False);
            Assert.That(DiceModification.TryApply(50, consecutive, 2, random, out var improved), Is.True);
            Assert.That(improved.Faces, Is.EqualTo(new BigInteger[] { 0, 1, 3, 3, 4, 5 }));
        }

        [Test]
        public void RedistributionIsUniformOverOrderedCompositionsBeforeSorting()
        {
            var zero = new SixSidedDie(0, 0, 0, 0, 0, 0);
            int[] pathsByNonzeroFaces = new int[4];
            int[] draws = new int[5];
            int sampleSpace = 4 * 5 * 6 * 7 * 8;
            for (int path = 0; path < sampleSpace; path++)
            {
                int remaining = path;
                for (int draw = 0; draw < draws.Length; draw++)
                {
                    int choices = 4 + draw;
                    draws[draw] = remaining % choices;
                    remaining /= choices;
                }

                var random = new SequenceRandom(draws);
                Assert.That(DiceModification.TryApply(63, zero, null, random, out var result), Is.True);
                Assert.That(result.Total, Is.EqualTo(new BigInteger(3)));
                pathsByNonzeroFaces[result.Faces.Count(value => value.Sign > 0)]++;
            }

            // There are respectively 6, 30 and 20 ordered compositions in these three categories.
            Assert.That(pathsByNonzeroFaces, Is.EqualTo(new[] { 0, 720, 3600, 2400 }));
        }

        [Test]
        public void RollEvaluatesEachTimeAndRedistributionAllowsValuesBeyondInt64()
        {
            BigInteger huge = BigInteger.Pow(10, 40);
            var die = new SixSidedDie(0, 0, 0, 0, 0, huge);
            int rolls = 0;
            var random = new SequenceRandom(new[] { 5, 5 });
            Assert.That(die.Roll(random, value => value + ++rolls), Is.EqualTo(huge + 1));
            Assert.That(die.Roll(random, value => value + ++rolls), Is.EqualTo(huge + 2));
            Assert.That(DiceModification.TryApply(64, die, null, new Random(1), out var redistributed), Is.True);
            Assert.That(redistributed.Total, Is.EqualTo(huge + 6));
            Assert.That(die[5], Is.EqualTo(huge));
        }

        private static void AssertFaces(int productId, SixSidedDie die, params BigInteger[] expected)
        {
            Assert.That(DiceModification.TryApply(productId, die, null, new Random(1), out var result), Is.True);
            Assert.That(result.Faces, Is.EqualTo(expected), $"Faces for product {productId}");
        }

        [Test]
        public void PreviewFacesEqualEveryPurchaseResultForFixedOutcomesAndIsNullOtherwise()
        {
            var dice = new[]
            {
                new SixSidedDie(0, 1, 2, 3, 4, 6), new SixSidedDie(1, 2, 3, 4, 5, 6), new SixSidedDie(2, 2, 3, 3, 5, 5),
                new SixSidedDie(7, 7, 7, 7, 7, 7)
            };
            int fixedProducts = 0;
            for (int productId = 1; productId <= 64; productId++)
            {
                bool isFixed = DiceModification.HasFixedOutcome(productId);
                if (isFixed) fixedProducts++;
                bool selects = DiceModification.RequiresFaceSelection(productId);
                var faces = selects ? Enumerable.Range(0, SixSidedDie.FaceCount).Select(face => (int?)face) : new int?[] { null };
                foreach (var die in dice)
                {
                    if (selects)
                        Assert.That(DiceModification.PreviewFaces(productId, die), Is.Null, $"Product {productId} without a face");

                    foreach (var face in faces)
                    {
                        string context = $"Product {productId}, die [{string.Join(",", die.Faces)}], face {face}";
                        var preview = DiceModification.PreviewFaces(productId, die, face);
                        bool eligible = DiceModification.IsEligible(productId, die, face);
                        if (!isFixed || !eligible)
                        {
                            Assert.That(preview, Is.Null, context);
                            continue;
                        }

                        Assert.That(preview, Is.Not.Null, context);
                        for (int seed = 1; seed <= 3; seed++)
                        {
                            Assert.That(DiceModification.TryApply(productId, die, face, new Random(seed), out var bought), Is.True, context);
                            Assert.That(bought.Faces, Is.EqualTo(preview.Faces), context + $" seed {seed}");
                        }
                    }
                }
            }

            // 무작위 14종: 01·02·03·07·08·13·14(무작위 면), 18·19·20·54(도박 폭 1~5), 35(무작위 희생), 63·64(재분배).
            Assert.That(fixedProducts, Is.EqualTo(50));
        }

        [Test]
        public void ProductsWithoutAFixedOutcomeReallyProduceMoreThanOneResult()
        {
            var die = new SixSidedDie(0, 1, 2, 3, 4, 6); // 첫 테스트에서 26번 외 전부 자격 있음(26번은 무작위가 아님)
            for (int productId = 1; productId <= 64; productId++)
            {
                if (DiceModification.HasFixedOutcome(productId))
                    continue;

                int? face = DiceModification.RequiresFaceSelection(productId) ? 2 : (int?)null;
                var outcomes = Enumerable.Range(1, 60).Select(seed =>
                {
                    Assert.That(DiceModification.TryApply(productId, die, face, new Random(seed), out var bought), Is.True);
                    return string.Join(",", bought.Faces);
                }).Distinct().Count();
                Assert.That(outcomes, Is.GreaterThan(1), $"Product {productId}");
            }
        }

        private sealed class SequenceRandom : Random
        {
            private readonly int[] draws;
            private int cursor;

            public SequenceRandom(int[] draws)
            {
                this.draws = draws;
            }

            public override int Next(int maxValue)
            {
                int draw = draws[cursor++];
                if (draw < 0 || draw >= maxValue)
                    throw new InvalidOperationException("A scripted draw was outside the sample space.");
                return draw;
            }
        }
    }
}
