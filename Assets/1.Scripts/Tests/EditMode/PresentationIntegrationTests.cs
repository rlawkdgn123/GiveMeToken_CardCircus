using System.Numerics;
using Game.Presentation.Art;
using Game.Presentation.Common;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Game.Project.Tests
{
    public sealed class PresentationIntegrationTests
    {
        [Test]
        public void BigNumberTextDisplaysEveryDigitWithoutWrapping()
        {
            var obj = new GameObject("P0 number", typeof(TextMeshPro), typeof(BigNumberText));
            try
            {
                const string digits = "123456789012345678901234567890";
                var display = obj.GetComponent<BigNumberText>();
                display.Show(BigInteger.Parse(digits), 1f, Color.white);

                Assert.That(display.Label.text, Is.EqualTo(digits));
                Assert.That(display.Label.textWrappingMode, Is.EqualTo(TextWrappingModes.NoWrap));
                Assert.That(display.Label.overflowMode, Is.EqualTo(TextOverflowModes.Overflow));
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }

        [TestCase(true, "Universal Render Pipeline/Lit")]
        [TestCase(false, "Universal Render Pipeline/Unlit")]
        public void MaterialLibraryResolvesUrpShadersInEditor(bool lit, string shaderName)
        {
            try
            {
                var material = lit ? MaterialLibrary.Lit(Color.white) : MaterialLibrary.Unlit(Color.white);
                Assert.That(material.shader.name, Is.EqualTo(shaderName));
            }
            finally
            {
                MaterialLibrary.ClearCache();
            }
        }
    }
}
