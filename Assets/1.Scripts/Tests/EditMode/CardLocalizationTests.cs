using System.Linq;
using System.Text.RegularExpressions;
using Game.Core.Combat;
using Game.Data.Combat;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

namespace Game.Project.Tests
{
    /// <summary>
    /// 카드 문구 키(CARD_SET_1 9절, T105): 카드 카탈로그(5자리 번호 103장, 기본 카드 포함)의 모든 카드가 ko·en 문자열 표에
    /// <c>card.{id}.name</c>과 <c>card.{id}.text</c>를 갖는다. 기본 카드(IsBasic)의 보스 강화 문구
    /// <c>card.{id}.text.bonus</c>는 「+ {bonus}」 자리 하나를 가진다. 문구 내용(숫자)은 화면 문구 초안(9절)이 기준이라 여기서는 키와 자리만 본다.
    /// 옛 「피해:」 문구와 단계 규칙 대조는 카드 모델이 바뀌어 없앴다.
    /// </summary>
    public sealed class CardLocalizationTests
    {
        [TestCase("ko")]
        [TestCase("en")]
        public void EveryCatalogCardHasNameAndText(string locale)
        {
            var cards = CombatDataLoader.LoadDefault().Cards;
            Assert.That(cards.Count, Is.EqualTo(103));
            var table = GetTable(locale);

            foreach (var card in cards)
            {
                GetEntry(table, "card." + card.Id + ".name");
                GetEntry(table, "card." + card.Id + ".text");
            }
        }

        [TestCase("ko")]
        [TestCase("en")]
        public void BasicCardsHaveTheBonusPlaceholderOnlyInTheBoostedText(string locale)
        {
            var basics = CombatDataLoader.LoadDefault().Cards.Where(card => card.IsBasic).ToArray();
            Assert.That(basics.Select(card => card.Id), Is.EquivalentTo(new[] { "10000", "10100" }));
            var table = GetTable(locale);

            foreach (var card in basics)
            {
                string plain = GetEntry(table, "card." + card.Id + ".text").LocalizedValue;
                var boosted = GetEntry(table, "card." + card.Id + ".text.bonus");

                Assert.That(plain, Does.Not.Contain("{bonus}"), locale + " " + card.Id);
                Assert.That(boosted.IsSmart, Is.False, locale + " " + card.Id);
                Assert.That(boosted.LocalizedValue, Does.Match(@"\+\s*\{bonus\}"), locale + " " + card.Id);
                Assert.That(Regex.Matches(boosted.LocalizedValue, @"\{bonus\}").Count, Is.EqualTo(1), locale + " " + card.Id);
            }
        }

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
