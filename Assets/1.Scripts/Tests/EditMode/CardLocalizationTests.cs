using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Core.Combat;
using Game.Data.Combat;
using Game.Data.Simulation;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    /// <summary>
    /// 카드 문구(CARD_SET_1 5절)의 숫자가 카드 데이터(3절 JSON을 읽은 단계)와 같은지 대조한다(N33).
    /// 규칙 절은 단계 순서대로의 규칙과, 「피해:」 뒤는 타격 주사위 번호와 hit.factor와 맞춘다.
    /// </summary>
    public sealed class CardLocalizationTests
    {
        [TestCase("ko")]
        [TestCase("en")]
        public void CardEffectsMatchTheCatalogSteps(string locale)
        {
            var cards = SimulationDataLoader.LoadDefault().Settings.Shop.Cards.Products.Select(product => product.Card)
                .ToArray();
            Assert.That(cards, Is.Not.Empty);
            var table = GetTable(locale);
            bool korean = locale == "ko";

            foreach (var card in cards)
            {
                var name = GetEntry(table, "card." + card.Id + ".name");
                if (korean)
                    Assert.That(name.LocalizedValue, Is.EqualTo(card.Name), card.Id);

                string key = "card." + card.Id + ".text";
                string context = locale + "/" + key;
                var text = GetEntry(table, key).LocalizedValue;
                string[] parts = text.Split(new[] { korean ? "피해:" : "Damage:" }, StringSplitOptions.None);
                Assert.That(parts.Length, Is.EqualTo(2), context);
                string[] clauses = parts[0].Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(clause => clause.Trim()).Where(clause => clause.Length > 0).ToArray();
                Assert.That(clauses.Length, Is.EqualTo(card.DiceRules.Count), context + " rule count");
                for (int index = 0; index < clauses.Length; index++)
                    AssertRule(clauses[index], card.DiceRules[index], card.DiceCount, korean, context + " rule " + (index + 1));

                AssertHits(parts[1], card, korean, context);
            }
        }

        [TestCase("ko")]
        [TestCase("en")]
        public void BasicCardUsesOneDieAndOnlyTheBoostedTextHasThePlainBonusPlaceholder(string locale)
        {
            var basic = CombatDataLoader.LoadDefault().BaseCard;
            var hitDice = basic.Steps.Where(step => step.Hit != null).Select(step => step.Die).ToArray();
            Assert.That(basic.DiceCount, Is.EqualTo(1));
            Assert.That(basic.DiceRules, Is.Empty);
            Assert.That(basic.Steps.Single().Hit.Numerator, Is.EqualTo(basic.Steps.Single().Hit.Denominator));

            var table = GetTable(locale);
            GetEntry(table, "card.basic.name");
            string plain = GetEntry(table, "card.basic.text").LocalizedValue;
            var boosted = GetEntry(table, "card.basic.text.bonus");

            Assert.That(Numbers(plain), Is.EqualTo(hitDice), locale);
            Assert.That(Numbers(boosted.LocalizedValue), Is.EqualTo(hitDice), locale);
            Assert.That(plain, Does.Not.Contain("{bonus}"), locale);
            Assert.That(boosted.IsSmart, Is.False, locale);
            Assert.That(boosted.LocalizedValue, Does.Match(@"\+\s*\{bonus\}"), locale);
            Assert.That(Regex.Matches(boosted.LocalizedValue, @"\{bonus\}").Count, Is.EqualTo(1), locale);
        }

        private static void AssertRule(string clause, CardDiceRule rule, int diceCount, bool korean, string context)
        {
            string odd = korean ? "홀수" : @"\bodd\b";
            string even = korean ? "짝수" : @"\beven\b";
            Assert.That(rule.Condition, Is.EqualTo("odd").Or.EqualTo("even"), context + " condition");
            Assert.That(Regex.IsMatch(clause, odd), Is.EqualTo(rule.Condition == "odd"), context);
            Assert.That(Regex.IsMatch(clause, even), Is.EqualTo(rule.Condition == "even"), context);

            var modifier = Regex.Match(clause, @"(?<operation>[×+])\s*(?<value>[0-9]+)\s*$");
            Assert.That(modifier.Success, Is.True, context);
            Assert.That(rule.Operation, Is.EqualTo("mul").Or.EqualTo("add"), context + " operation");
            Assert.That(modifier.Groups["operation"].Value, Is.EqualTo(rule.Operation == "mul" ? "×" : "+"), context);
            Assert.That(int.Parse(modifier.Groups["value"].Value, CultureInfo.InvariantCulture),
                Is.EqualTo((int)rule.Operand), context + " modifier value");

            var expected = new[] { rule.SourceDie }.Concat(rule.Target.GetDice(rule.SourceDie, diceCount));
            Assert.That(Numbers(clause.Substring(0, modifier.Index)), Is.EqualTo(expected), context + " source and target dice");
        }

        /// <summary>「피해:」 뒤: 타격 주사위 번호(범위 1~4 / 1 to 4 포함)와 배율(× 소수, 없으면 1), 내림 표기.</summary>
        private static void AssertHits(string text, CardDefinition card, bool korean, string context)
        {
            var hits = card.Steps.Where(step => step.Hit != null).ToArray();
            Assert.That(hits, Is.Not.Empty, context + " hits");
            var factors = hits.Select(step => (decimal)step.Hit.Numerator / (decimal)step.Hit.Denominator).Distinct().ToArray();
            Assert.That(factors.Length, Is.EqualTo(1), context + " one shared factor in the text");
            decimal expectedFactor = factors[0];

            string rounding = korean ? "(내림)" : "(rounded down)";
            Assert.That(text.Contains(rounding),
                Is.EqualTo(expectedFactor < 1 || decimal.Truncate(expectedFactor) != expectedFactor), context + " rounding");

            string body = text.Replace(rounding, string.Empty);
            var factor = Regex.Match(body, @"×\s*(?<value>[0-9]+(\.[0-9]+)?)");
            decimal actualFactor = factor.Success
                ? decimal.Parse(factor.Groups["value"].Value, CultureInfo.InvariantCulture)
                : 1m;
            Assert.That(actualFactor, Is.EqualTo(expectedFactor), context + " hit.factor");
            if (factor.Success)
                body = body.Remove(factor.Index, factor.Length);

            Assert.That(DiceNumbers(body, korean), Is.EqualTo(hits.Select(step => step.Die)), context + " hit dice");
        }

        /// <summary>숫자를 차례로 읽되 「a~b번」(한국어)·「a to b」(영어) 범위는 펼친다.</summary>
        private static int[] DiceNumbers(string text, bool korean)
        {
            var range = new Regex(korean ? @"(?<from>[0-9]+)\s*~\s*(?<to>[0-9]+)" : @"(?<from>[0-9]+)\s+to\s+(?<to>[0-9]+)");
            var result = new List<int>();
            int position = 0;
            foreach (Match match in range.Matches(text))
            {
                result.AddRange(Numbers(text.Substring(position, match.Index - position)));
                int from = int.Parse(match.Groups["from"].Value, CultureInfo.InvariantCulture);
                int to = int.Parse(match.Groups["to"].Value, CultureInfo.InvariantCulture);
                result.AddRange(Enumerable.Range(from, to - from + 1));
                position = match.Index + match.Length;
            }

            result.AddRange(Numbers(text.Substring(position)));
            return result.ToArray();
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
    }
}
