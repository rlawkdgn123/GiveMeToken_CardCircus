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
            // 보스 9행(T86)은 같은 보스끼리 이름 키 하나(nameId)를 쓴다.
            var nameIds = enemies.Select(enemy => string.IsNullOrEmpty(enemy.nameId) ? enemy.id : enemy.nameId)
                .Distinct().ToArray();
            Assert.That(registered, Is.EquivalentTo(nameIds.Select(EnemyText.NameKey)));
            Assert.That(nameIds.Select(id => table.GetEntry(EnemyText.NameKey(id)).LocalizedValue), Is.All.Not.Empty);

            UiText.SetResolver(key => table.GetEntry(key)?.LocalizedValue);
            try
            {
                // Event battles use the same Medium enemy definition as a general battle in that chapter.
                foreach (var row in enemies.Where(enemy => enemy.tier == "Medium"))
                {
                    // 실제 행처럼 nameId(없으면 id)·pack을 준다: 새 풀 행은 id(pack-p-order-o-medium)에 이름 키가 없고 nameId(chapter-o-medium)에 있다.
                    var enemy = new EnemyDefinition(row.id, row.chapter, EnemyTier.Medium, row.manpower,
                        row.cardsPerAction, row.attackDiceCount, row.attackFaces, nameId: row.nameId, pack: row.pack);
                    Assert.That(EnemyText.Name(enemy), Is.EqualTo(string.Format(mediumName, row.chapter)));
                }
            }
            finally
            {
                UiText.SetResolver(null);
            }
        }

        // 감사 지적: 보스 9행(T86)이 화면에서 실제로 「챕터 {bossOf} 보스」로 나오는가. 이름 키는 행 id가 아니라 NameId에 있다.
        [TestCase("ko", "챕터 {0} 보스")]
        [TestCase("en", "Chapter {0} Boss")]
        public void EveryBossRowShowsItsChapterBossNameThroughNameId(string locale, string bossName)
        {
            var resource = Resources.Load<TextAsset>("CardCircus/CombatBalance");
            Assert.That(resource, Is.Not.Null);
            var bosses = JsonUtility.FromJson<CombatData>(resource.text).enemies.Where(enemy => enemy.tier == "Boss").ToArray();
            Assert.That(bosses.Length, Is.EqualTo(9), "3 bosses x 3 entry orders");
            var table = (StringTable)LocalizationEditorSettings.GetStringTableCollection("UI").GetTable(locale);

            UiText.SetResolver(key => table.GetEntry(key)?.LocalizedValue);
            try
            {
                string unnamed = UiText.Get("battle.enemy.unnamed", "(이름 미정)");
                foreach (var row in bosses)
                {
                    Assert.That(row.bossOf, Is.InRange(1, 3), row.id);
                    Assert.That(row.nameId, Is.Not.Null.And.Not.Empty, row.id);
                    var enemy = new EnemyDefinition(row.id, row.chapter, EnemyTier.Boss, row.manpower, row.cardsPerAction,
                        row.attackDiceCount, row.attackFaces, bossOf: row.bossOf, nameId: row.nameId);

                    string shown = EnemyText.Name(enemy);
                    Assert.That(shown, Is.EqualTo(string.Format(bossName, row.bossOf)), row.id);
                    Assert.That(shown, Is.Not.EqualTo(unnamed), row.id);

                    // 행 id(boss-n-order-m)에는 이름 키가 없다 — 그래서 NameId를 써야 한다.
                    Assert.That(table.GetEntry(EnemyText.NameKey(row.id)), Is.Null, row.id);
                    var withoutNameId = new EnemyDefinition(row.id, row.chapter, EnemyTier.Boss, row.manpower,
                        row.cardsPerAction, row.attackDiceCount, row.attackFaces, bossOf: row.bossOf);
                    Assert.That(EnemyText.Name(withoutNameId), Is.EqualTo(unnamed), row.id);
                }

                Assert.That(bosses.Select(row => EnemyText.Name(new EnemyDefinition(row.id, row.chapter, EnemyTier.Boss,
                        row.manpower, row.cardsPerAction, row.attackDiceCount, row.attackFaces, bossOf: row.bossOf,
                        nameId: row.nameId))).Distinct().Count(), Is.EqualTo(3), "one name per boss, shared across entry orders");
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
            public int pack;
            public string tier;
            public int manpower;
            public int cardsPerAction;
            public int attackDiceCount;
            public int[] attackFaces;
            public string nameId;
            public int bossOf;
        }
#pragma warning restore CS0649
    }
}
