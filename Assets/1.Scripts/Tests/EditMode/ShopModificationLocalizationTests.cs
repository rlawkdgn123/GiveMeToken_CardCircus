using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Core.Dice;
using Game.Presentation.Common;
using Game.Presentation.Shop;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    public sealed class ShopModificationLocalizationTests
    {
        [TestCase("ko")]
        [TestCase("en")]
        public void ShopTextSourceCoversEveryProductAndEffectNumbersMatchRules(string locale)
        {
            var asset = Resources.Load<TextAsset>("CardCircus/ShopSimulation");
            Assert.That(asset, Is.Not.Null);
            int[] ids = JsonUtility.FromJson<ShopCatalog>(asset.text).tiers.SelectMany(tier => tier.productIds).ToArray();
            Assert.That(ids, Is.EquivalentTo(Enumerable.Range(1, 64)));
            var table = (StringTable)LocalizationEditorSettings.GetStringTableCollection("UI").GetTable(locale);
            var registered = table.Values.Select(entry => entry.Key)
                .Where(key => Regex.IsMatch(key, @"^shop\.mod\.[0-9]+\.(name|effect)$"));
            Assert.That(registered, Is.EquivalentTo(ids.SelectMany(id => new[] { $"shop.mod.{id}.name", $"shop.mod.{id}.effect" })));

            // The operands live in Core. Read them here without adding a dependency from the UI to the rules.
            var rules = (Array)typeof(DiceModification).GetField("Rules", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            var source = new DefaultShopTextSource();
            UiText.SetResolver(key => table.GetEntry(key)?.LocalizedValue);
            try
            {
                foreach (int id in ids)
                {
                    string key = $"shop.mod.{id}";
                    string name = table.GetEntry(key + ".name").LocalizedValue;
                    string effect = table.GetEntry(key + ".effect").LocalizedValue;
                    Assert.That(name, Is.Not.Empty, key);
                    Assert.That(effect, Is.Not.Empty, key);
                    Assert.That(source.ModificationName(id), Is.EqualTo(name), key);
                    Assert.That(source.ModificationEffect(id), Is.EqualTo(effect), key);
                    Assert.That(Numbers(effect), Is.EquivalentTo(RuleNumbers(id, rules.GetValue(id - 1))),
                        $"{locale}/{key}.effect: {effect}");
                }
            }
            finally
            {
                UiText.SetResolver(null);
            }
        }

        private static int[] Numbers(string effect)
        {
            // Ignore the English distinctness phrase, which does not specify a face count.
            effect = effect.Replace("no two faces match", string.Empty);
            return Regex.Matches(effect, @"[0-9]+|\b(?:two|three|four|six|두|세|네|여섯)\b", RegexOptions.IgnoreCase)
                .Cast<Match>().Select(match => match.Value.ToLowerInvariant() switch
                {
                    "two" or "두" => 2,
                    "three" or "세" => 3,
                    "four" or "네" => 4,
                    "six" or "여섯" => 6,
                    _ => int.Parse(match.Value, CultureInfo.InvariantCulture)
                }).ToArray();
        }

        private static int[] RuleNumbers(int id, object rule)
        {
            int Read(string field) => (int)rule.GetType().GetField(field).GetValue(rule);
            int amount = Read("Amount");
            int count = Read("Count");
            int bonus = Read("Bonus");
            int threshold = Read("Threshold");
            return id switch
            {
                18 or 19 or 20 or 54 or 58 => new[] { amount, bonus },
                25 => new[] { 3, amount },
                >= 28 and <= 35 => count == 1
                    ? new[] { amount - 1, amount, bonus }
                    : new[] { amount - 1, count, amount, bonus },
                >= 36 and <= 41 => count == 1
                    ? new[] { threshold, threshold, bonus }
                    : new[] { threshold, threshold, count, bonus },
                43 or 44 or 45 => new[] { amount - 1, amount, bonus },
                42 or 46 or 47 => new[] { amount, bonus },
                48 or 49 => new[] { count, SixSidedDie.FaceCount - count, amount, bonus },
                59 => new[] { threshold, SixSidedDie.FaceCount },
                60 => Enumerable.Repeat(amount, SixSidedDie.FaceCount - 1).Concat(new[] { threshold, threshold }).ToArray(),
                61 => Array.Empty<int>(),
                62 => new[] { count, SixSidedDie.FaceCount - count },
                _ => count == 1 ? new[] { amount } : new[] { count, amount }
            };
        }

#pragma warning disable CS0649 // JsonUtility populates these fields.
        [Serializable]
        private sealed class ShopCatalog
        {
            public ShopTier[] tiers;
        }

        [Serializable]
        private sealed class ShopTier
        {
            public int[] productIds;
        }
#pragma warning restore CS0649
    }
}
