using System.Numerics;
using Game.Presentation.Art;
using Game.Presentation.Common;
using NUnit.Framework;

namespace Game.Project.Tests
{
    public sealed class PresentationPureTests
    {
        [Test]
        public void BigNumbersKeepEveryDigit()
        {
            var huge = BigInteger.Parse("123456789012345678901234567890");
            Assert.That(BigNumberFormat.ToText(huge), Is.EqualTo("123456789012345678901234567890"));
            Assert.That(BigNumberFormat.ToText(BigInteger.Zero), Is.EqualTo("0"));
            Assert.That(BigNumberFormat.Signed(new BigInteger(5)), Is.EqualTo("+5"));
            Assert.That(BigNumberFormat.Signed(new BigInteger(-3)), Is.EqualTo("-3"));
            Assert.That(BigNumberFormat.DigitCount(new BigInteger(-120)), Is.EqualTo(3));
        }

        [Test]
        public void DiceFaceRatiosFollowTheAgreedRule()
        {
            Assert.That(DiceFaceSizing.HeightRatio(BigInteger.Zero), Is.EqualTo(0.55f));
            Assert.That(DiceFaceSizing.HeightRatio(new BigInteger(12)), Is.EqualTo(0.55f));
            Assert.That(DiceFaceSizing.HeightRatio(new BigInteger(123)), Is.EqualTo(0.42f));
            Assert.That(DiceFaceSizing.HeightRatio(new BigInteger(1234)), Is.LessThan(0.42f));
            Assert.That(DiceFaceSizing.HeightRatio(new BigInteger(12345)),
                Is.LessThan(DiceFaceSizing.HeightRatio(new BigInteger(1234))));
            Assert.That(DiceFaceSizing.NeedsAssistiveDisplay(new BigInteger(12)), Is.False);
            Assert.That(DiceFaceSizing.NeedsAssistiveDisplay(BigInteger.Pow(10, 9)), Is.True);
        }

        [Test]
        public void SlotKeysAreUniqueAndKnown()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var key in ArtSlotKeys.All) Assert.That(seen.Add(key), Is.True, key);
            Assert.That(ArtSlotKeys.IsKnown("Dice.Face"), Is.True);
            Assert.That(ArtSlotKeys.IsKnown("dice.face"), Is.False);
        }

        [Test]
        public void ProceduralNoiseIsDeterministic()
        {
            Assert.That(ProceduralTextures.Hash01(3, 4, 7), Is.EqualTo(ProceduralTextures.Hash01(3, 4, 7)));
        }
    }
}
