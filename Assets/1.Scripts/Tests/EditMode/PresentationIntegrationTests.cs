using System.Numerics;
using Game.Presentation.Art;
using Game.Presentation.Battle;
using Game.Presentation.Common;
using Game.Core.Combat;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    public sealed class PresentationIntegrationTests
    {
        [TestCase("ko", "기본 공격", "1번 주사위의 눈만큼 피해.", "1번 주사위의 눈 + 4만큼 피해.")]
        [TestCase("en", "Basic Attack", "Damage equal to die 1.", "Damage equal to die 1 + 4.")]
        public void CardTextUsesLocalizedNameAndASeparateBoostedTemplate(string locale, string name,
            string normalText, string boostedText)
        {
            var table = (StringTable)LocalizationEditorSettings.GetStringTableCollection("UI").GetTable(locale);
            UiText.SetResolver(key => table.GetEntry(key)?.LocalizedValue);
            try
            {
                var basic = new CardDefinition("10000", CardTier.Basic, 3, null, false, new[] { new CardDie(1, CardDieKind.Attack) });
                var source = new DefaultCardTextSource();
                Assert.That(DefaultCardTextSource.GetName(basic), Is.EqualTo(name));
                Assert.That(source.Describe(basic), Is.EqualTo(normalText));
                Assert.That(source.Describe(basic, new BigInteger(4)), Is.EqualTo(boostedText));
            }
            finally
            {
                UiText.SetResolver(null);
            }
        }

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
