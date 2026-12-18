using System;
using System.Diagnostics;
using System.IO;
using Game.Data.Combat;
using System.Linq;
using System.Numerics;
using Game.App.Simulation;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;
using static Game.Rules.Tests.TestCards;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 벤치마크 정책이 쓰는 정확 기대값(<see cref="CardExpectation"/>)을 CARD_SET_1 3절 표(소수 첫째 자리 반올림)와 손계산 값에 대조한다.
    /// 노업글 면 1~6, 상대 방어도 0, 카드 전 방어도 0.
    /// </summary>
    public sealed class CardExpectationTests
    {
        private static readonly SixSidedDie Plain = new SixSidedDie(1, 2, 3, 4, 5, 6);
        private static readonly SixSidedDie[] PlainDice = Enumerable.Repeat(Plain, 4).ToArray();

        private static double Per(BigInteger scaled) => (double)(scaled * 1000000000 / CardExpectation.Scale) / 1e9;

        private static void Check(CardDefinition card, double damage, double block, double basicBonus = 0)
        {
            var value = CardExpectation.Measure(card, PlainDice, (BigInteger)basicBonus);
            Assert.That(Per(value.Damage), Is.EqualTo(damage).Within(0.051), $"{card.Id} 피해");
            Assert.That(Per(value.Block), Is.EqualTo(block).Within(0.051), $"{card.Id} 방어도");
            Assert.That(Per(value.Value), Is.EqualTo(damage + block).Within(0.102));
        }

        [Test] public void Basic10000() => Check(C10000(), 3.5, 0.0);
        [Test] public void Basic10100() => Check(C10100(), 0.0, 3.5);
        [Test] public void Basic10000WithBossBonus() => Check(C10000(), 5.5, 0.0, 2);
        [Test] public void Basic10100WithBossBonus() => Check(C10100(), 0.0, 7.5, 4);
        [Test] public void Card10002() => Check(C10002(), 10.5, 0.0);
        [Test] public void Card10004() => Check(C10004(), 4.2, 0.0);
        [Test] public void Card10007() => Check(C10007(), 6.5, 2.0);
        [Test] public void Card10009() => Check(C10009(), 15.0, 0.0);
        [Test] public void Card10102() => Check(C10102(), 0.0, 6.4);
        [Test] public void Card20007() => Check(C20007(), 9.5, 0.0);
        [Test] public void Card20206() => Check(C20206(), 6.7, 5.0);
        [Test] public void Card30601() => Check(C30601(), 6.4, 7.0);
        [Test] public void Card30602() => Check(C30602(), 10.5, 0.0);
        [Test] public void Card30607() => Check(C30607(), 6.0, 7.0);
        [Test] public void Card40004() => Check(C40004(), 3.5, 0.0);
        [Test] public void Card40801() => Check(C40801(), 10.3, 3.5);
        [Test] public void Card41401() => Check(C41401(), 4.5, 10.5);
        [Test] public void Card40102() => Check(C40102(), 10.5, 14.0);

        [Test]
        public void ExactValueOf10004MatchesTheClosedForm()
        {
            // E = 3.5 + (1/6)(3.5 + (1/6)·3.5)
            var value = CardExpectation.Measure(C10004(), PlainDice, 0);
            Assert.That(Per(value.Damage), Is.EqualTo(3.5 + (3.5 + 3.5 / 6) / 6).Within(1e-8));
        }

        [Test]
        public void LargeFacesAndRepeatedFacesAreWeightedByCount()
        {
            // 면 {2,2,2,8,8,8}이 어느 주사위든: 기대 눈 5.
            var die = new SixSidedDie(2, 2, 2, 8, 8, 8);
            var value = CardExpectation.Measure(C10000(), Enumerable.Repeat(die, 4).ToArray(), 0);
            Assert.That(Per(value.Damage), Is.EqualTo(5.0).Within(1e-8));

            var huge = BigInteger.Pow(10, 60);
            var big = new SixSidedDie(huge, huge, huge, huge, huge, huge);
            var bigValue = CardExpectation.Measure(C10000(), Enumerable.Repeat(big, 4).ToArray(), 0);
            Assert.That(bigValue.Damage, Is.EqualTo(huge * CardExpectation.Scale));
        }

        // P-002: 정책은 빌드 스냅샷마다 덱 카드 전부를 Measure한다. 정확 열거는 굴림 경로 수가 6^굴림 수로 늘어나므로,
        // 카탈로그 103장(기본 카드 포함) 전부가 예외 없이 1초 안에 끝나는지 최악 조건(서로 다른 면 6개 = 가지 6개)에서 잰다.
        [Test]
        public void EveryCatalogCardMeasuresExactlyWithinTheLimit()
        {
            var catalog = CardJsonReader.ReadCatalog(File.ReadAllText(FindCardSet()), "CardSet1.json");
            Assert.That(catalog.Count, Is.EqualTo(103));

            var report = new System.Text.StringBuilder();
            var slow = new System.Collections.Generic.List<string>();
            var failed = new System.Collections.Generic.List<string>();
            var total = Stopwatch.StartNew();
            int maxRolls = 0;
            long maxPaths = 0;
            string maxPathCard = "";
            double slowest = 0;
            string slowestCard = "";
            foreach (var card in catalog)
            {
                var watch = Stopwatch.StartNew();
                try
                {
                    var value = CardExpectation.Measure(card, PlainDice, card.IsBasic ? 4 : 0);
                    watch.Stop();
                    double ms = watch.Elapsed.TotalMilliseconds;
                    report.AppendLine($"{card.Id} rolls={value.MaxRolls} randoms={value.MaxRandoms} paths={value.PathCount} {ms:F1}ms");
                    maxRolls = Math.Max(maxRolls, value.MaxRolls);
                    if (value.PathCount > maxPaths) { maxPaths = value.PathCount; maxPathCard = card.Id; }
                    if (ms > slowest) { slowest = ms; slowestCard = card.Id; }
                    if (ms > 1000)
                        slow.Add($"{card.Id} {ms:F0}ms paths={value.PathCount}");
                }
                catch (Exception error)
                {
                    failed.Add($"{card.Id}: {error.GetType().Name} {error.Message}");
                }
            }

            total.Stop();
            string summary = $"카드 {catalog.Count}장 · 굴림 수 최댓값 {maxRolls} · 경로 수 최댓값 {maxPaths}({maxPathCard}) · 가장 느린 카드 {slowestCard} {slowest:F1}ms · 총 {total.Elapsed.TotalMilliseconds:F0}ms";
            Console.WriteLine(report.ToString());
            Console.WriteLine(summary);
            Assert.That(failed, Is.Empty, "측정 예외: " + string.Join("; ", failed));
            Assert.That(slow, Is.Empty, "1초를 넘은 카드: " + string.Join("; ", slow) + " / " + summary);
        }

        private static string FindCardSet()
        {
            string overrideDir = Environment.GetEnvironmentVariable("CARDSET1_DIR");
            if (!string.IsNullOrEmpty(overrideDir) && File.Exists(Path.Combine(overrideDir, "CardSet1.json")))
                return Path.Combine(overrideDir, "CardSet1.json");

            string dir = Directory.GetCurrentDirectory();
            for (int step = 0; step < 8 && dir != null; step++, dir = Directory.GetParent(dir)?.FullName)
            {
                string staged = Path.Combine(dir, "Document", "Other", "T105", "stage", "Resources", "CardSet1.json");
                if (File.Exists(staged))
                    return staged;
                string live = Path.Combine(dir, "Assets", "3.Resources", "Balance", "Combat", "Resources", "CardCircus", "CardSet1.json");
                if (File.Exists(live))
                    return live;
            }

            throw new FileNotFoundException("CardSet1.json was not found (set CARDSET1_DIR or run from the project root).");
        }

        [Test]
        public void CardsNeedTheDiceTheyRoll()
        {
            Assert.Throws<ArgumentException>(() => CardExpectation.Measure(C20206(), new[] { Plain }, 0));
            Assert.Throws<ArgumentNullException>(() => CardExpectation.Measure(null, PlainDice, 0));
        }
    }
}
