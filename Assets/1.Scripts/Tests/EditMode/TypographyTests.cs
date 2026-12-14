using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.TextCore.LowLevel;

namespace Game.Project.Tests
{
    public sealed class TypographyTests
    {
        private const string HangulSample = "한글 주사위 카드 서커스";

        [Test]
        public void TmpUsesPackagedHangulFallbackAndRealBoldFace()
        {
            var regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/3.Resources/Fonts/NotoSansKR-Regular SDF.asset");
            var bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/3.Resources/Fonts/NotoSansKR-Bold SDF.asset");
            var liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            Assert.That(regular, Is.Not.Null);
            Assert.That(bold, Is.Not.Null);
            Assert.That(liberation, Is.Not.Null);
            Assert.That(TMP_Settings.defaultFontAsset, Is.SameAs(regular));
            Assert.That(TMP_Settings.fallbackFontAssets, Does.Contain(regular));
            Assert.That(regular.fontWeightTable[(int)FontWeight.Bold / 100].regularTypeface, Is.SameAs(bold));

            var preview = new GameObject("Typography Preview") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var text = preview.AddComponent<TextMeshPro>();
                text.font = liberation;
                AssertHangulUses(text, regular);

                text.font = regular;
                text.fontStyle = FontStyles.Bold;
                AssertHangulUses(text, bold);
            }
            finally
            {
                Object.DestroyImmediate(preview);
            }
        }

        [Test]
        public void ProductAndLocaleTablesUseTheTemporaryTitle()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection("UI");
            var english = (StringTable)collection.GetTable("en");
            var korean = (StringTable)collection.GetTable("ko");

            Assert.That(PlayerSettings.productName, Is.EqualTo("Cardice Circus"));
            Assert.That(english.GetEntry("game.title")?.LocalizedValue, Is.EqualTo(PlayerSettings.productName));
            Assert.That(korean.GetEntry("game.title")?.LocalizedValue, Is.EqualTo(PlayerSettings.productName));
        }

        [Test]
        public void KoreanStringTablesHaveGlyphsInThePackagedFont()
        {
            var font = TMP_Settings.defaultFontAsset;
            FontEngine.InitializeFontEngine();
            Assert.That(FontEngine.LoadFontFace(font.sourceFontFile), Is.EqualTo(FontEngineError.Success));

            int entriesChecked = 0;
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            {
                foreach (var table in collection.StringTables)
                {
                    if (table.LocaleIdentifier.Code != "ko")
                        continue;

                    foreach (var entry in table.Values)
                    {
                        entriesChecked++;
                        string value = entry.LocalizedValue ?? string.Empty;
                        for (int index = 0; index < value.Length; index++)
                        {
                            if (char.IsControl(value[index]))
                                continue;

                            bool hasSurrogatePair = char.IsHighSurrogate(value[index]);
                            uint character = hasSurrogatePair ? (uint)char.ConvertToUtf32(value, index) : value[index];
                            Assert.That(FontEngine.TryGetGlyphWithUnicodeValue(character, GlyphLoadFlags.LOAD_DEFAULT, out _), Is.True,
                                $"{collection.TableCollectionName}/{entry.Key} (ko) is missing glyph U+{character:X4}.");
                            if (hasSurrogatePair)
                                index++;
                        }
                    }
                }
            }
            Assert.That(entriesChecked, Is.Positive, "No Korean localization entries were checked.");
        }

        private static void AssertHangulUses(TextMeshPro text, TMP_FontAsset expectedFont)
        {
            text.text = HangulSample;
            text.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

            Assert.That(text.textInfo.characterCount, Is.EqualTo(HangulSample.Length));
            for (int index = 0; index < HangulSample.Length; index++)
            {
                char character = HangulSample[index];
                if (character == ' ')
                    continue;

                var info = text.textInfo.characterInfo[index];
                Assert.That(info.character, Is.EqualTo(character));
                Assert.That(info.fontAsset, Is.SameAs(expectedFont), $"Unexpected font for '{character}'.");
            }
        }
    }
}
