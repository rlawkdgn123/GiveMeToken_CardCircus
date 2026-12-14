using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    public sealed class CardLocalizationTests
    {
        [TestCase("ko")]
        [TestCase("en")]
        public void CardEffectsMatchTheImportedCardCatalog(string locale)
        {
            var asset = Resources.Load<TextAsset>("CardCircus/CardSet1");
            Assert.That(asset, Is.Not.Null);
            var catalog = JsonUtility.FromJson<CardCatalog>(asset.text);
            Assert.That(catalog?.cards, Is.Not.Empty);
            var table = GetTable(locale);
            bool korean = locale == "ko";

            foreach (var card in catalog.cards)
            {
                var name = GetEntry(table, "card." + card.id + ".name");
                if (korean)
                    Assert.That(name.LocalizedValue, Is.EqualTo(card.name), card.id);

                string key = "card." + card.id + ".text";
                string context = locale + "/" + key;
                var text = GetEntry(table, key).LocalizedValue;
                string[] parts = text.Split(new[] { korean ? "피해:" : "Damage:" }, StringSplitOptions.None);
                Assert.That(parts.Length, Is.EqualTo(2), context);
                string[] clauses = parts[0].Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(clause => clause.Trim()).Where(clause => clause.Length > 0).ToArray();
                Assert.That(clauses.Length, Is.EqualTo(card.rules.Length), context);
                for (int index = 0; index < clauses.Length; index++)
                    AssertRule(clauses[index], card.rules[index], korean, context + " rule " + (index + 1));

                AssertDamage(parts[1], card.damage, korean, context);
            }
        }

        [TestCase("ko")]
        [TestCase("en")]
        public void BasicCardUsesOneDieAndOnlyTheBoostedTextHasThePlainBonusPlaceholder(string locale)
        {
            var table = GetTable(locale);
            GetEntry(table, "card.basic.name");
            string plain = GetEntry(table, "card.basic.text").LocalizedValue;
            var boosted = GetEntry(table, "card.basic.text.bonus");

            Assert.That(Numbers(plain), Is.EqualTo(new[] { 1 }), locale);
            Assert.That(Numbers(boosted.LocalizedValue), Is.EqualTo(new[] { 1 }), locale);
            Assert.That(plain, Does.Not.Contain("{bonus}"), locale);
            Assert.That(boosted.IsSmart, Is.False, locale);
            Assert.That(boosted.LocalizedValue, Does.Match(@"\+\s*\{bonus\}"), locale);
            Assert.That(Regex.Matches(boosted.LocalizedValue, @"\{bonus\}").Count, Is.EqualTo(1), locale);
        }

        private static void AssertRule(string clause, RuleData rule, bool korean, string context)
        {
            string odd = korean ? "홀수" : @"\bodd\b";
            string even = korean ? "짝수" : @"\beven\b";
            Assert.That(rule.cond, Is.EqualTo("odd").Or.EqualTo("even"), context + " condition");
            Assert.That(Regex.IsMatch(clause, odd), Is.EqualTo(rule.cond == "odd"), context);
            Assert.That(Regex.IsMatch(clause, even), Is.EqualTo(rule.cond == "even"), context);

            var modifier = Regex.Match(clause, @"(?<operation>[×+])\s*(?<value>[0-9]+)\s*$");
            Assert.That(modifier.Success, Is.True, context);
            Assert.That(rule.op, Is.EqualTo("mul").Or.EqualTo("add"), context + " operation");
            Assert.That(modifier.Groups["operation"].Value, Is.EqualTo(rule.op == "mul" ? "×" : "+"), context);
            Assert.That(int.Parse(modifier.Groups["value"].Value, CultureInfo.InvariantCulture), Is.EqualTo(rule.value),
                context + " modifier value");

            int[] targets = rule.target switch
            {
                "self" => new[] { rule.src },
                "after_all" => Enumerable.Range(rule.src + 1, 4 - rule.src).ToArray(),
                _ => new[] { int.Parse(rule.target, CultureInfo.InvariantCulture) }
            };
            Assert.That(Numbers(clause.Substring(0, modifier.Index)), Is.EqualTo(new[] { rule.src }.Concat(targets)),
                context + " source and target dice");
        }

        private static void AssertDamage(string text, DamageData damage, bool korean, string context)
        {
            string rounding = korean ? "(내림)" : "(rounded down)";
            decimal expectedFactor = decimal.Parse(damage.factor, CultureInfo.InvariantCulture);
            Assert.That(text.Contains(rounding), Is.EqualTo(expectedFactor < 1 || decimal.Truncate(expectedFactor) != expectedFactor),
                context + " rounding");

            string[] expression = text.Replace(rounding, string.Empty).Trim().TrimEnd('.').Split('×');
            Assert.That(expression.Length, Is.InRange(1, 2), context + " factor");
            decimal actualFactor = expression.Length == 1
                ? 1
                : decimal.Parse(expression[1], CultureInfo.InvariantCulture);
            Assert.That(actualFactor, Is.EqualTo(expectedFactor), context + " factor");

            string dice = expression[0];
            int[] diceNumbers = Numbers(dice);
            if (dice.Contains(korean ? "네 주사위" : "all four dice"))
            {
                Assert.That(diceNumbers, Is.Empty, context + " dice");
                diceNumbers = new[] { 1, 2, 3, 4 };
            }
            Assert.That(diceNumbers, Is.EqualTo(damage.dice), context + " damage dice");
        }

        private static int[] Numbers(string text) => Regex.Matches(text, "[0-9]+").Cast<Match>()
            .Select(match => int.Parse(match.Value, CultureInfo.InvariantCulture)).ToArray();

        private static StringTable GetTable(string locale)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection("UI");
            Assert.That(collection, Is.Not.Null);
            var table = (StringTable)collection.GetTable(locale);
            Assert.That(table, Is.Not.Null, locale);
            return table;
        }

        private static StringTableEntry GetEntry(StringTable table, string key)
        {
            var entry = table.GetEntry(key);
            Assert.That(entry, Is.Not.Null, key);
            Assert.That(entry.Key, Is.EqualTo(key));
            Assert.That(entry.LocalizedValue, Is.Not.Null.And.Not.Empty, key);
            return entry;
        }

        // JsonUtility populates these fields from the imported catalog.
#pragma warning disable CS0649
        [Serializable]
        private sealed class CardCatalog
        {
            public CardData[] cards;
        }

        [Serializable]
        private sealed class CardData
        {
            public string id;
            public string name;
            public RuleData[] rules;
            public DamageData damage;
        }

        [Serializable]
        private sealed class RuleData
        {
            public int src;
            public string cond;
            public string target;
            public string op;
            public int value;
        }

        [Serializable]
        private sealed class DamageData
        {
            public int[] dice;
            public string factor;
        }
#pragma warning restore CS0649
    }
}
