using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    public sealed class UiTextDocumentTests
    {
        [TestCase("ko", 1)]
        [TestCase("en", 2)]
        public void EveryDocumentedUiStringMatchesItsSharedKey(string locale, int column)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection("UI");
            var table = (StringTable)collection.GetTable(locale);
            var path = Path.Combine(Application.dataPath, "../Document/GameContext/UI_TEXT_1.md");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in File.ReadLines(path))
            {
                var row = line.Trim();
                if (!row.StartsWith("|", StringComparison.Ordinal)) continue;
                var cells = row.Trim('|').Split('|');
                var key = cells[0].Trim();
                if (key == "키" || key.StartsWith("-", StringComparison.Ordinal)) continue;

                Assert.That(cells.Length, Is.GreaterThanOrEqualTo(3), row);
                Assert.That(keys.Add(key), Is.True, "Duplicate key: " + key);
                var shared = collection.SharedData.GetEntry(key);
                Assert.That(shared, Is.Not.Null, key);
                var entry = table.GetEntry(shared.Id);
                Assert.That(entry, Is.Not.Null, locale + "/" + key);
                Assert.That(entry.LocalizedValue, Is.EqualTo(cells[column].Trim()), locale + "/" + key);
            }
            Assert.That(keys, Is.Not.Empty);
        }
    }
}
