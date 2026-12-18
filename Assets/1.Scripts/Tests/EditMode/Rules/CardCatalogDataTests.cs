using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using Game.Core.Combat;
using Game.Data.Combat;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 카드 카탈로그(CardSet1.json 103장) 데이터 테스트. JSON 텍스트를 파일에서 읽어 <see cref="CardJsonReader.ReadCatalog"/>로 파싱하므로
    /// Unity 없이 헤드리스로도 돈다(Resources 불필요). 파일 위치: 환경 변수 CARDSET1_DIR → T105 스테이징(Document/Other/T105/stage/Resources)
    /// → 프로젝트의 Assets/3.Resources/Balance/Combat/Resources/CardCircus 순서로 찾는다(작업 폴더에서 위로 올라가며).
    /// </summary>
    public sealed class CardCatalogDataTests
    {
        private static readonly string[] StrongIds =
        {
            "20105", "20107", "20202", "30104", "30202", "30204", "30306", "30402", "30403", "30404",
            "30605", "30606", "40001", "40003", "40102", "40201", "40203", "40501", "40502"
        };

        private static readonly string[] RetiredIds = { "10010", "20009", "20208", "20209", "20210" };

        // CARD_SET_1 3절 표(노업글 면 1~6, 적 방어도 0, 카드 전 방어도 0, 적은 죽지 않음)의 피해·방어도 기대값.
        private static readonly (string Id, double Damage, double Block)[] Expected =
        {
            ("10000", 3.5, 0.0),
            ("10001", 9.5, 0.0),
            ("10002", 10.5, 0.0),
            ("10003", 3.5, 0.0),
            ("10004", 4.2, 0.0),
            ("10005", 4.5, 0.0),
            ("10006", 3.5, 0.0),
            ("10007", 6.5, 2.0),
            ("10008", 6.5, 0.0),
            ("10009", 15.0, 0.0),
            ("10100", 0.0, 3.5),
            ("10101", 0.0, 9.5),
            ("10102", 0.0, 6.4),
            ("10103", 0.0, 4.5),
            ("10104", 1.5, 6.5),
            ("10105", 0.0, 4.5),
            ("10106", 0.0, 3.5),
            ("10107", 0.0, 13.5),
            ("20000", 7.0, 0.0),
            ("20001", 9.0, 0.0),
            ("20002", 7.5, 0.0),
            ("20003", 7.6, 0.0),
            ("20004", 7.8, 0.0),
            ("20005", 8.0, 0.0),
            ("20006", 9.3, 0.0),
            ("20007", 9.5, 0.0),
            ("20008", 9.4, 0.0),
            ("20100", 3.5, 3.5),
            ("20101", 6.5, 6.5),
            ("20102", 6.5, 6.5),
            ("20103", 4.5, 3.5),
            ("20104", 3.5, 4.5),
            ("20105", 9.5, 9.5),
            ("20106", 6.5, 4.2),
            ("20107", 15.5, 3.5),
            ("20200", 3.5, 3.5),
            ("20201", 3.5, 3.5),
            ("20202", 9.5, 9.5),
            ("20203", 5.5, 3.5),
            ("20204", 15.5, 0.0),
            ("20205", 10.2, 3.5),
            ("20206", 6.7, 5.0),
            ("20207", 3.5, 3.5),
            ("20300", 0.0, 7.0),
            ("20301", 4.0, 7.0),
            ("20302", 0.0, 10.5),
            ("30000", 10.5, 0.0),
            ("30001", 16.5, 0.0),
            ("30002", 16.5, 0.0),
            ("30003", 11.6, 0.0),
            ("30004", 13.5, 0.0),
            ("30005", 10.5, 3.5),
            ("30006", 12.5, 0.0),
            ("30101", 13.0, 3.5),
            ("30102", 7.0, 6.5),
            ("30103", 9.0, 6.5),
            ("30104", 16.0, 3.5),
            ("30105", 7.0, 3.5),
            ("30200", 7.0, 3.5),
            ("30201", 9.0, 3.5),
            ("30202", 11.0, 7.5),
            ("30203", 11.0, 5.5),
            ("30204", 16.0, 3.5),
            ("30300", 3.5, 7.0),
            ("30301", 9.5, 7.0),
            ("30302", 4.1, 7.0),
            ("30303", 4.5, 7.0),
            ("30304", 4.0, 7.0),
            ("30305", 3.5, 12.0),
            ("30306", 6.0, 13.0),
            ("30400", 7.0, 3.5),
            ("30401", 11.0, 3.5),
            ("30402", 19.0, 3.5),
            ("30403", 19.0, 0.0),
            ("30404", 13.0, 5.5),
            ("30601", 6.4, 7.0),
            ("30602", 10.5, 0.0),
            ("30603", 3.5, 7.0),
            ("30604", 3.5, 7.0),
            ("30605", 11.5, 7.0),
            ("30606", 11.5, 7.0),
            ("30607", 6.0, 7.0),
            ("40000", 14.0, 0.0),
            ("40001", 17.1, 0.0),
            ("40002", 14.0, 0.0),
            ("40003", 18.3, 0.0),
            ("40004", 3.5, 0.0),
            ("40101", 10.5, 4.3),
            ("40102", 10.5, 14.0),
            ("40201", 10.5, 6.5),
            ("40202", 10.5, 4.5),
            ("40203", 21.0, 3.5),
            ("40500", 7.0, 7.0),
            ("40501", 11.5, 11.5),
            ("40502", 16.0, 16.0),
            ("40503", 8.0, 8.0),
            ("40504", 0.0, 0.0),
            ("40800", 10.5, 3.5),
            ("40801", 10.3, 3.5),
            ("41201", 9.0, 7.0),
            ("41401", 4.5, 10.5),
            ("41402", 5.5, 10.5),
            ("41500", 0.0, 14.0),
        };

        private static string directory;
        private static string text;
        private static IReadOnlyList<CardDefinition> catalog;

        private static string ResourceDir()
        {
            if (directory != null)
                return directory;
            string overrideDir = Environment.GetEnvironmentVariable("CARDSET1_DIR");
            if (!string.IsNullOrEmpty(overrideDir) && File.Exists(Path.Combine(overrideDir, "CardSet1.json")))
                return directory = overrideDir;

            string dir = System.IO.Directory.GetCurrentDirectory();
            for (int step = 0; step < 8 && dir != null; step++, dir = System.IO.Directory.GetParent(dir)?.FullName)
            {
                string staged = Path.Combine(dir, "Document", "Other", "T105", "stage", "Resources");
                if (File.Exists(Path.Combine(staged, "CardSet1.json")))
                    return directory = staged;
                string live = Path.Combine(dir, "Assets", "3.Resources", "Balance", "Combat", "Resources", "CardCircus");
                if (File.Exists(Path.Combine(live, "CardSet1.json")))
                    return directory = live;
            }

            throw new FileNotFoundException("CardSet1.json was not found (set CARDSET1_DIR or run from the project root).");
        }

        private static string Text() => text ?? (text = File.ReadAllText(Path.Combine(ResourceDir(), "CardSet1.json")));

        private static IReadOnlyList<CardDefinition> Catalog() =>
            catalog ?? (catalog = CardJsonReader.ReadCatalog(Text(), "CardSet1.json"));

        private static CardDefinition Card(string id) => Catalog().Single(card => card.Id == id);

        // ---- 규모·번호 ----

        [Test]
        public void CatalogHas103CardsWithUniqueSortedIds()
        {
            var cards = Catalog();
            Assert.That(cards.Count, Is.EqualTo(103), "상점 101 + 기본 2");
            Assert.That(cards.Select(card => card.Id).Distinct().Count(), Is.EqualTo(103));
            Assert.That(cards.Select(card => card.Id).ToList(), Is.Ordered.Using<string>(string.CompareOrdinal), "번호 순");
            Assert.That(cards.Count(card => !card.IsBasic), Is.EqualTo(101));
            Assert.That(cards.Count(card => card.Tier == CardTier.Normal), Is.EqualTo(82));
            Assert.That(cards.Count(card => card.Tier == CardTier.Strong), Is.EqualTo(19));
        }

        [Test]
        public void RetiredAndOldIdsAreAbsent()
        {
            var ids = Catalog().Select(card => card.Id).ToList();
            foreach (string retired in RetiredIds)
                Assert.That(ids, Does.Not.Contain(retired), retired + " 임시 번호는 쓰지 않는다");
            Assert.That(ids.Where(id => !Regex.IsMatch(id, "^[1-4][0-9]{4}$")), Is.Empty, "옛 N1~S3 같은 id 없음");
        }

        [Test]
        public void NumberingMatchesDiceCountAndKinds()
        {
            var failures = new List<string>();
            foreach (var card in Catalog())
            {
                int k = card.DiceCount;
                int a = card.Id[0] - '0';
                int bb = int.Parse(card.Id.Substring(1, 2));
                int cc = int.Parse(card.Id.Substring(3, 2));
                if (a != k)
                    failures.Add($"{card.Id}: A={a} but {k} dice");
                if (bb >= (1 << k))
                    failures.Add($"{card.Id}: BB={bb} does not fit {k} dice");
                for (int index = 0; index < k; index++)
                {
                    // 공 = 0, 수 = 1, 1번 주사위가 가장 높은 자리.
                    var expected = ((bb >> (k - 1 - index)) & 1) == 0 ? CardDieKind.Attack : CardDieKind.Guard;
                    if (card.Dice[index].Kind != expected)
                        failures.Add($"{card.Id}: die {index + 1} is {card.Dice[index].Kind}, BB says {expected}");
                }

                bool hasEffect = card.Dice.Any(die => die.Effects.Count > 0 || die.Roll.Mode != CardRollMode.Single);
                if (cc == 0 && hasEffect)
                    failures.Add($"{card.Id}: CC=00 is the no-effect card");
                if (cc != 0 && !hasEffect)
                    failures.Add($"{card.Id}: CC={cc:00} needs an effect");
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        // ---- 등급·비용·가격 ----

        [Test]
        public void TierCostAndPriceFollowSection3()
        {
            var failures = new List<string>();
            foreach (var card in Catalog())
            {
                if (card.Id == "10000" || card.Id == "10100")
                {
                    if (card.Tier != CardTier.Basic || card.Cost != 3 || card.Price != null)
                        failures.Add($"{card.Id}: basic card must be tier basic, cost 3, no price");
                }
                else if (StrongIds.Contains(card.Id))
                {
                    if (card.Tier != CardTier.Strong || card.Cost != 4 || card.Price != 10)
                        failures.Add($"{card.Id}: strong card must be cost 4, price 10 (got {card.Tier} {card.Cost} {card.Price})");
                }
                else if (card.Tier != CardTier.Normal || card.Cost != 3 || card.Price != 6)
                {
                    failures.Add($"{card.Id}: normal card must be cost 3, price 6 (got {card.Tier} {card.Cost} {card.Price})");
                }
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        [Test]
        public void BasicCardsAreNotRemovableAndEveryShopCardIs()
        {
            foreach (string id in new[] { "10000", "10100" })
            {
                var card = Card(id);
                Assert.That(card.Removable, Is.False, id);
                Assert.That(card.IsBasic, Is.True, id);
                Assert.That(card.DiceCount, Is.EqualTo(1), id);
                Assert.That(card.Dice[0].Effects, Is.Empty, id);
            }

            Assert.That(Card("10000").Dice[0].Kind, Is.EqualTo(CardDieKind.Attack));
            Assert.That(Card("10100").Dice[0].Kind, Is.EqualTo(CardDieKind.Guard));
            Assert.That(Catalog().Where(card => !card.IsBasic).All(card => card.Removable), Is.True);
        }

        [Test]
        public void StartingDeckInCombatBalanceIsThreeAttackAndThreeGuardBasicCards()
        {
            string balance = File.ReadAllText(Path.Combine(ResourceDir(), "CombatBalance.json"));
            var match = Regex.Match(balance, "\"startingDeck\"\\s*:\\s*\\[([^\\]]*)\\]");
            Assert.That(match.Success, Is.True, "battleSetup.startingDeck");
            var ids = Regex.Matches(match.Groups[1].Value, "\"(\\d+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.That(ids, Is.EqualTo(new[] { "10000", "10000", "10000", "10100", "10100", "10100" }), "T120: new draw rule, 3 + 3");
            foreach (string id in ids)
                Assert.That(Card(id).IsBasic, Is.True, id);
            Assert.That(balance, Does.Not.Contain("startingDeckCount"), "장수는 배열 길이로 읽는다");
        }

        [Test]
        public void ShopCardsAreSellableThroughTheirTier()
        {
            // 상점 상품은 카드의 등급에서 온다(기본 카드는 상품이 될 수 없다).
            foreach (var card in Catalog().Where(card => !card.IsBasic))
                Assert.That(card.Price, Is.EqualTo(card.Tier == CardTier.Strong ? 10 : 6), card.Id);
        }

        // ---- 형식 대표 사례(JSON → 모델) ----

        [Test]
        public void Card20206ReadsTheSection6Example()
        {
            var card = Card("20206");
            Assert.That(card.Dice.Select(die => die.Kind), Is.EqualTo(new[] { CardDieKind.Guard, CardDieKind.Attack }));
            var before = card.Dice[0].Effects.Single();
            Assert.That(before.Phase, Is.EqualTo(CardPhase.Before));
            Assert.That(before.Condition.Kind, Is.EqualTo(CardConditionKind.Even));
            Assert.That(before.Do.Single().Kind, Is.EqualTo(CardOpKind.Add));
            var after = card.Dice[1].Effects.Single();
            Assert.That(after.Phase, Is.EqualTo(CardPhase.After));
            Assert.That(after.Do.Select(op => op.Kind), Is.EqualTo(new[] { CardOpKind.ExtraDamage, CardOpKind.HalveBlock }));
            Assert.That(after.Do[0].Value.Kind, Is.EqualTo(CardValueKind.Block));
            Assert.That(after.Do[1].Round, Is.EqualTo(CardRound.Ceil));
        }

        [Test]
        public void RollModesAndFirstUseOnlyAndElseAreRead()
        {
            Assert.That(Card("10105").Dice[0].Roll.Mode, Is.EqualTo(CardRollMode.MaxOf));
            Assert.That(Card("10105").Dice[0].Roll.Count, Is.EqualTo(2));
            Assert.That(Card("30303").Dice[0].Roll.Mode, Is.EqualTo(CardRollMode.MaxOf));
            Assert.That(Card("40102").Dice[3].Roll.Mode, Is.EqualTo(CardRollMode.MinOf));
            Assert.That(Card("40102").Dice[3].Roll.Count, Is.EqualTo(3));
            Assert.That(Card("30601").Dice[2].Effects.Single().FirstUseOnly, Is.True);
            Assert.That(Card("30601").Dice[2].Effects.Single().Do.Single().Times.Kind, Is.EqualTo(CardValueKind.CountBelowSelf));
            var coin = Card("40504").Dice[0].Effects.Single();
            Assert.That(coin.Do.Single().Kind, Is.EqualTo(CardOpKind.Set));
            Assert.That(coin.Else.Single().Kind, Is.EqualTo(CardOpKind.Set));
            Assert.That(Card("41401").Dice[2].Effects.Single().Do.Single().Target.Kind, Is.EqualTo(CardTargetKind.Last));
        }

        [Test]
        public void ArithmeticValuesAreRead()
        {
            var half = Card("20301").Dice[0].Effects.Single().Do.Single().Value;
            Assert.That(half.Kind, Is.EqualTo(CardValueKind.Half));
            Assert.That(half.Round, Is.EqualTo(CardRound.Ceil));
            var perOne = Card("30102").Dice[2].Effects.Single().Do.Single().Value;
            Assert.That(perOne.Kind, Is.EqualTo(CardValueKind.Mul));
            Assert.That(perOne.Operands.Select(operand => operand.Kind), Is.EqualTo(new[] { CardValueKind.Const, CardValueKind.CountCur }));
        }

        [Test]
        public void OnlyTheTwoDamageOutcomeCardsAreBannedFromEnemyDecks()
        {
            var readers = Catalog().Where(card => card.ReadsDamageOutcome).Select(card => card.Id).ToList();
            Assert.That(readers, Is.EqualTo(new[] { "30005", "30105" }));
        }

        // ---- 3절 기대값 ----

        [Test]
        public void ExpectedTableCoversEveryCardOnce()
        {
            Assert.That(Expected.Select(row => row.Id).ToList(), Is.EqualTo(Catalog().Select(card => card.Id).ToList()));
        }

        [Test]
        public void SampledAveragesMatchSection3ForAll103Cards()
        {
            const int samples = 100000;
            const double tolerance = 0.1;
            var failures = new List<string>();
            for (int index = 0; index < Expected.Length; index++)
            {
                var row = Expected[index];
                var card = Card(row.Id);
                var random = new Random(20261216 + index);
                double damage = 0, block = 0;
                for (int count = 0; count < samples; count++)
                {
                    var side = new TestSide(random);
                    var result = CardEvaluator.Resolve(card, side);
                    damage += (double)result.DamageDealt;
                    block += (double)side.OwnBlock;
                }

                damage /= samples;
                block /= samples;
                if (Math.Abs(damage - row.Damage) > tolerance)
                    failures.Add($"{row.Id} damage {damage:0.000} vs {row.Damage:0.0}");
                if (Math.Abs(block - row.Block) > tolerance)
                    failures.Add($"{row.Id} block {block:0.000} vs {row.Block:0.0}");
            }

            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        // ---- 형식 오류: 카드 id와 위치 ----

        private const string GoodDie = "{\"kind\":\"attack\",\"roll\":{\"mode\":\"single\"},\"effects\":[]}";

        private static string One(string id, string diceJson, string extra = "") =>
            "{\"cards\":[{\"id\":\"" + id + "\",\"tier\":\"normal\",\"cost\":3,\"price\":6,\"removable\":true," + extra +
            "\"dice\":[" + diceJson + "]}]}";

        private static string DieWith(string effectJson) =>
            "{\"kind\":\"attack\",\"roll\":{\"mode\":\"single\"},\"effects\":[" + effectJson + "]}";

        private static CardDataException Rejects(string json)
        {
            var error = Assert.Throws<CardDataException>(() => CardJsonReader.ReadCatalog(json, "test.json"));
            Assert.That(error.Message, Does.Contain("test.json"));
            Assert.That(error.Message, Does.Contain(error.Location));
            if (error.CardId != null)
                Assert.That(error.Message, Does.Contain("'" + error.CardId + "'"));
            return error;
        }

        [Test]
        public void ReaderAcceptsAMinimalCard()
        {
            var cards = CardJsonReader.ReadCatalog(One("10000", GoodDie), "test.json");
            Assert.That(cards.Single().Id, Is.EqualTo("10000"));
        }

        [Test]
        public void SyntaxErrorsCarryLineAndColumn()
        {
            var error = Rejects("{\n\"cards\": [\n  {\"id\": }]}");
            Assert.That(error.CardId, Is.Null);
            Assert.That(error.Location, Is.EqualTo("line 3, column 10"));
            Assert.That(Rejects("").Location, Does.StartWith("line "));
        }

        [Test]
        public void UnknownFieldsAndOldFormatCarryCardIdAndPath()
        {
            var name = Rejects(One("20000", GoodDie + "," + GoodDie, "\"name\":\"old\","));
            Assert.That(name.CardId, Is.EqualTo("20000"));
            Assert.That(name.Location, Is.EqualTo("cards[0].name"));
            Assert.That(Rejects(One("10000", GoodDie, "\"steps\":[],")).Location, Is.EqualTo("cards[0].steps"));
            Assert.That(Rejects(One("10000", "{\"kind\":\"attack\",\"hit\":{\"factor\":1}}")).Location, Is.EqualTo("cards[0].dice[0].hit"));
        }

        [Test]
        public void BadFieldValuesCarryCardIdAndPath()
        {
            Assert.That(Rejects(One("10000", GoodDie.Replace("attack", "heal"))).Location, Is.EqualTo("cards[0].dice[0].kind"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"during\",\"do\":[{\"op\":\"add\",\"to\":\"self\",\"v\":1}]}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].phase"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"before\",\"do\":[{\"op\":\"explode\"}]}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].do[0].op"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"before\",\"if\":{\"t\":\"maybe\"},\"do\":[{\"op\":\"add\",\"to\":\"self\",\"v\":1}]}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].if.t"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"before\",\"do\":[{\"op\":\"add\",\"to\":\"self\",\"v\":{\"cur\":\"self\",\"orig\":\"self\"}}]}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].do[0].v"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"before\",\"do\":[{\"op\":\"add\",\"to\":\"self\",\"v\":1.5}]}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].do[0].v"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"before\",\"do\":[]}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].do"));
            Assert.That(Rejects(One("10000", DieWith("{\"phase\":\"before\"}"))).Location,
                Is.EqualTo("cards[0].dice[0].effects[0].do"));
        }

        [Test]
        public void MissingOrWrongCardFieldsAreRejected()
        {
            var noPrice = Rejects("{\"cards\":[{\"id\":\"10001\",\"tier\":\"normal\",\"cost\":3,\"removable\":true,\"dice\":[" + GoodDie + "]}]}");
            Assert.That(noPrice.CardId, Is.EqualTo("10001"));
            Assert.That(noPrice.Location, Is.EqualTo("cards[0].price"));
            Assert.That(Rejects("{\"cards\":[{\"id\":\"10000\",\"tier\":\"basic\",\"cost\":3,\"price\":6,\"removable\":false,\"dice\":[" + GoodDie + "]}]}").Location,
                Is.EqualTo("cards[0].price"));
            Assert.That(Rejects("{\"cards\":[{\"id\":\"10000\",\"tier\":\"basic\",\"cost\":3.5,\"price\":null,\"removable\":false,\"dice\":[" + GoodDie + "]}]}").Location,
                Is.EqualTo("cards[0].cost"));
            Assert.That(Rejects("{\"cards\":[{\"id\":\"10000\",\"tier\":\"gold\",\"cost\":3,\"price\":6,\"removable\":true,\"dice\":[" + GoodDie + "]}]}").Location,
                Is.EqualTo("cards[0].tier"));
            Assert.That(Rejects("{\"cards\":[{\"id\":\"10000\",\"tier\":\"normal\",\"cost\":3,\"price\":6,\"dice\":[" + GoodDie + "]}]}").Location,
                Is.EqualTo("cards[0].removable"));
            Assert.That(Rejects(One("10000", GoodDie + "," + GoodDie + "," + GoodDie + "," + GoodDie + "," + GoodDie)).Location,
                Is.EqualTo("cards[0].dice"));
            Assert.That(Rejects("{\"cards\":[]}").Location, Is.EqualTo("cards"));
        }

        [Test]
        public void DuplicateIdsAreRejectedAtTheSecondCard()
        {
            string card = "{\"id\":\"10000\",\"tier\":\"normal\",\"cost\":3,\"price\":6,\"removable\":true,\"dice\":[" + GoodDie + "]}";
            var error = Rejects("{\"cards\":[" + card + "," + card + "]}");
            Assert.That(error.CardId, Is.EqualTo("10000"));
            Assert.That(error.Location, Is.EqualTo("cards[1].id"));
        }

        [Test]
        public void ModelValidationFailuresKeepCardIdAndLocation()
        {
            // 1번 주사위가 아직 굴리지 않은 2번 주사위의 눈을 읽는다.
            string later = DieWith("{\"phase\":\"before\",\"do\":[{\"op\":\"add\",\"to\":\"self\",\"v\":{\"cur\":2}}]}");
            var refError = Rejects(One("20000", later + "," + GoodDie));
            Assert.That(refError.CardId, Is.EqualTo("20000"));
            Assert.That(refError.Location, Does.StartWith("cards[0]"));
            Assert.That(refError.Message, Does.Contain("die 1"));

            // reroll은 before 전용.
            var reroll = Rejects(One("10003", DieWith("{\"phase\":\"after\",\"do\":[{\"op\":\"reroll\",\"max\":2}]}")));
            Assert.That(reroll.CardId, Is.EqualTo("10003"));
            Assert.That(reroll.Location, Does.StartWith("cards[0]"));

            // 이미 처리한 주사위는 바꿀 수 없다.
            string back = DieWith("{\"phase\":\"before\",\"do\":[{\"op\":\"add\",\"to\":1,\"v\":1}]}");
            var target = Rejects(One("20000", GoodDie + "," + back));
            Assert.That(target.CardId, Is.EqualTo("20000"));
        }
    }
}
