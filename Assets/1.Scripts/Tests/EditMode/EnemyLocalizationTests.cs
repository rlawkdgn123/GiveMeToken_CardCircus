using System;
using System.Linq;
using Game.Core.Combat;
using Game.Presentation.Battle;
using Game.Presentation.Common;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    public sealed class EnemyLocalizationTests
    {
        [TestCase("ko", "챕터 {0} 보통 적")]
        [TestCase("en", "Chapter {0} Medium Foe")]
        public void EnemyNamesCoverCombatCatalogAndUseMediumNamesForEvents(string locale, string mediumName)
        {
            var resource = Resources.Load<TextAsset>("CardCircus/CombatBalance");
            Assert.That(resource, Is.Not.Null);
            var enemies = JsonUtility.FromJson<CombatData>(resource.text).enemies;
            var table = (StringTable)LocalizationEditorSettings.GetStringTableCollection("UI").GetTable(locale);
            var registered = table.Values.Select(entry => entry.Key)
                .Where(key => key.StartsWith("enemy.", StringComparison.Ordinal) &&
                    key.EndsWith(".name", StringComparison.Ordinal));
            Assert.That(registered, Is.EquivalentTo(enemies.Select(enemy => EnemyText.NameKey(enemy.id))));
            Assert.That(enemies.Select(enemy => table.GetEntry(EnemyText.NameKey(enemy.id)).LocalizedValue),
                Is.All.Not.Empty);

            UiText.SetResolver(key => table.GetEntry(key)?.LocalizedValue);
            try
            {
                // Event battles use the same Medium enemy definition as a general battle in that chapter.
                foreach (var row in enemies.Where(enemy => enemy.tier == "Medium"))
                {
                    var enemy = new EnemyDefinition(row.id, row.chapter, EnemyTier.Medium, row.manpower,
                        row.cardsPerAction, row.attackDiceCount, row.attackFaces);
                    Assert.That(EnemyText.Name(enemy), Is.EqualTo(string.Format(mediumName, row.chapter)));
                }
            }
            finally
            {
                UiText.SetResolver(null);
            }
        }

#pragma warning disable CS0649 // JsonUtility writes resource data into these fields.
        [Serializable]
        private sealed class CombatData
        {
            public EnemyData[] enemies;
        }

        [Serializable]
        private sealed class EnemyData
        {
            public string id;
            public int chapter;
            public string tier;
            public int manpower;
            public int cardsPerAction;
            public int attackDiceCount;
            public int[] attackFaces;
        }
#pragma warning restore CS0649
    }
}
