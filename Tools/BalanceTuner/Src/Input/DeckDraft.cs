using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BalanceTuner.Data;
using Game.Core.Combat;

namespace BalanceTuner.Input
{
    /// <summary>입력 파일의 행 하나: 팩 × 진입 순서 × 등급의 적 덱 행(다섯 축 독립 필드 + 인력).</summary>
    public sealed class DraftRow
    {
        public int Pack { get; set; }
        public int Order { get; set; }
        public EnemyTier Tier { get; set; }
        public int Manpower { get; set; }
        public EnemyDeckJson Deck { get; set; }

        /// <summary>코어에 아직 없는 카드 스탯 조정(조건 배수·타격 배율). 기록용이고 평가기는 무시한다(미지원).</summary>
        public string UnsupportedStatAdjustment { get; set; }

        public (int Pack, int Order, EnemyTier Tier) Key => (Pack, Order, Tier);

        public string Label => $"팩 {Pack} {Order}번째 {TierName(Tier)}";

        public DraftRow Clone() => new DraftRow
        {
            Pack = Pack,
            Order = Order,
            Tier = Tier,
            Manpower = Manpower,
            UnsupportedStatAdjustment = UnsupportedStatAdjustment,
            Deck = new EnemyDeckJson
            {
                dice = Deck.dice.Select(die => new DieJson { faces = (int[])die.faces.Clone() }).ToArray(),
                cards = (string[])Deck.cards.Clone(),
                order = Deck.order,
                chains = (Deck.chains ?? Array.Empty<ChainJson>()).Select(chain => new ChainJson { from = chain.from, to = chain.to }).ToArray(),
                refill = Deck.refill,
                counts = (int[])Deck.counts.Clone(),
                plays = (int[])Deck.plays.Clone(),
                phasePlayBonus = Deck.phasePlayBonus,
                phaseRefill = Deck.phaseRefill,
                phaseCounts = (Deck.phaseCounts ?? Array.Empty<int>()).ToArray()
            }
        };

        public static string TierName(EnemyTier tier) => tier switch
        {
            EnemyTier.Easy => "쉬움",
            EnemyTier.Medium => "중간",
            EnemyTier.Hard => "어려움",
            EnemyTier.Elite => "엘리트",
            EnemyTier.Boss => "보스",
            _ => tier.ToString()
        };
    }

    /// <summary>입력 파일을 현재 카드 모델로 읽을 수 없다(옛 카드 모델용 입력 등). 조용히 후보를 탈락시키지 않고 안내와 함께 멈춘다.</summary>
    public sealed class LegacyInputException : Exception
    {
        public LegacyInputException(string message) : base(message) { }
    }

    /// <summary>적 덱 행 45개(팩 3 × 진입 순서 3 × 등급 5). 한 후보 = 한 입력 파일.</summary>
    public sealed class DeckDraft
    {
        public const int PackCount = 3;
        public const int OrderCount = 3;
        public const int FullRowCount = PackCount * OrderCount * 5;

        public string Path { get; }
        public IReadOnlyList<DraftRow> Rows { get; }

        /// <summary>45행이 다 있지 않은 발췌 입력인가(파이프라인 시험용). 평가기는 양쪽 행이 있는 단조성 쌍만 비교한다.</summary>
        public bool IsPartial => Rows.Count != FullRowCount;

        /// <summary>입력 파일의 note(출처·채택 여부 안내). 출력에 그대로 보인다.</summary>
        public string Note { get; }

        /// <summary>옛 풀 행 입력인가(입력 파일 oldPool). 출력에 「시험용 옛 풀」 표시가 붙는다.</summary>
        public bool OldPool { get; set; }

        /// <summary>팩 1~3의 테마 카드 풀(입력 파일이 정한다). null이면 테마 검사를 건너뛴다.</summary>
        public IReadOnlyList<IReadOnlyList<string>> ThemePools { get; }

        /// <summary>적 덱에서 제외하는 카드 id(입력 파일 excludedCards). 열거기는 덱에 넣지 않고, 평가기는 덱에 있으면 테마 위반으로 센다.</summary>
        public IReadOnlyList<string> ExcludedCards { get; set; } = Array.Empty<string>();

        /// <summary>테마 풀 출처 안내(입력 파일 또는 --theme-pools 파일의 note).</summary>
        public string ThemeNote { get; set; }

        public DeckDraft(string path, IEnumerable<DraftRow> rows, string note = null, string[][] themePools = null)
        {
            Path = path;
            Note = note;
            ThemePools = themePools == null ? null : Array.AsReadOnly(themePools.Select(pool => (IReadOnlyList<string>)Array.AsReadOnly(pool)).ToArray());
            var list = rows.OrderBy(row => row.Pack).ThenBy(row => row.Order).ThenBy(row => row.Tier).ToArray();
            // v1.1: 완전한 입력은 45행이지만, 파이프라인 시험용 발췌(4-1 몇 행)는 일부 행만 받는다(IsPartial). 같은 자리를 두 번 적거나 범위 밖이면 거부.
            if (list.Length == 0 || list.Length > FullRowCount || list.Select(row => row.Key).Distinct().Count() != list.Length ||
                list.Any(row => row.Pack < 1 || row.Pack > PackCount || row.Order < 1 || row.Order > OrderCount))
                throw new InvalidDataException($"The input needs 1 to {FullRowCount} rows, each pack (1~{PackCount}) × entry order (1~{OrderCount}) × tier at most once (a full input has all {FullRowCount}).");
            Rows = Array.AsReadOnly(list);
        }

        public DraftRow Find(int pack, int order, EnemyTier tier) =>
            Rows.First(row => row.Pack == pack && row.Order == order && row.Tier == tier);

        /// <summary>한 행만 바꾼 새 입력(나머지 행은 그대로 공유).</summary>
        public DeckDraft WithRow(DraftRow replacement) => new DeckDraft(Path,
            Rows.Select(row => row.Key == replacement.Key ? replacement : row), Note,
            ThemePools?.Select(pool => pool.ToArray()).ToArray()) { OldPool = OldPool, ExcludedCards = ExcludedCards, ThemeNote = ThemeNote };

        /// <summary>테마 카드 풀·제외 목록을 파일(`--theme-pools`)로 바꾼 새 입력. 행은 그대로.</summary>
        public DeckDraft WithThemes(ThemePoolFile themes) => new DeckDraft(Path, Rows.Select(row => row.Clone()), Note,
            themes.ThemePools.Select(pool => pool.ToArray()).ToArray()) { OldPool = OldPool, ExcludedCards = themes.ExcludedCards, ThemeNote = themes.Note };

        public DeckDraft Clone() => new DeckDraft(Path, Rows.Select(row => row.Clone()), Note,
            ThemePools?.Select(pool => pool.ToArray()).ToArray()) { OldPool = OldPool, ExcludedCards = ExcludedCards, ThemeNote = ThemeNote };

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static DeckDraft Load(string path)
        {
            var file = JsonSerializer.Deserialize<FileJson>(File.ReadAllText(path), Options);
            if (file?.rows == null)
                throw new InvalidDataException($"Input '{path}' has no 'rows' array.");
            if (file.oldPool)
                throw new LegacyInputException($"'{path}'는 옛 카드 모델용 입력(oldPool)이다. v1.1부터 쓰지 않는다: 카드 id(basic·N1~S3)가 새 카탈로그(5자리 id)에 없어 읽을 수 없다. 새 풀 입력(예: Tools/BalanceTuner/input/new_pool_smoke.json)을 --input/--baseline으로 넘겨라. 옛 입력은 기록으로만 남아 있다.");
            return new DeckDraft(path, file.rows.Select(row =>
            {
                if (!Enum.TryParse(row.tier, out EnemyTier tier) || !Enum.IsDefined(typeof(EnemyTier), tier))
                    throw new InvalidDataException($"Input row (pack {row.pack}, order {row.order}) has an unknown tier '{row.tier}'.");
                if (row.enemyDeck?.dice == null || row.enemyDeck.cards == null || row.enemyDeck.counts == null || row.enemyDeck.plays == null)
                    throw new InvalidDataException($"Input row (pack {row.pack}, order {row.order}, {row.tier}) needs dice, cards, counts and plays.");
                return new DraftRow
                {
                    Pack = row.pack,
                    Order = row.order,
                    Tier = tier,
                    Manpower = row.manpower,
                    Deck = row.enemyDeck,
                    UnsupportedStatAdjustment = row.unsupportedStatAdjustment
                };
            }), file.note, file.themePools) { OldPool = file.oldPool, ExcludedCards = file.excludedCards ?? Array.Empty<string>(), ThemeNote = file.note };
        }

#pragma warning disable CS0649
        private sealed class FileJson { public string note; public bool oldPool; public string[][] themePools; public string[] excludedCards; public RowJson[] rows; }

        private sealed class RowJson
        {
            public int pack;
            public int order;
            public string tier;
            public int manpower;
            public EnemyDeckJson enemyDeck;
            public string unsupportedStatAdjustment;
        }
#pragma warning restore CS0649
    }

    /// <summary>후보가 기준 초안에서 바뀐 상수 개수(7-1 점수의 변경량 항).</summary>
    public static class ChangeCounter
    {
        public static int Count(DeckDraft baseline, DeckDraft candidate)
        {
            int total = 0;
            foreach (var row in candidate.Rows)
            {
                var before = baseline.Find(row.Pack, row.Order, row.Tier);
                total += Count(before, row);
            }
            return total;
        }

        public static int Count(DraftRow before, DraftRow after)
        {
            int changed = before.Manpower != after.Manpower ? 1 : 0;
            var a = before.Deck;
            var b = after.Deck;
            for (int die = 0; die < Math.Max(a.dice.Length, b.dice.Length); die++)
                changed += Positional(die < a.dice.Length ? a.dice[die].faces : null, die < b.dice.Length ? b.dice[die].faces : null);
            changed += Positional(a.cards, b.cards, StringComparer.Ordinal);
            changed += string.Equals(a.order, b.order, StringComparison.Ordinal) ? 0 : 1;
            var chainsA = (a.chains ?? Array.Empty<ChainJson>()).Select(chain => chain.from + ">" + chain.to).ToHashSet(StringComparer.Ordinal);
            var chainsB = (b.chains ?? Array.Empty<ChainJson>()).Select(chain => chain.from + ">" + chain.to).ToHashSet(StringComparer.Ordinal);
            changed += chainsA.Except(chainsB).Count() + chainsB.Except(chainsA).Count();
            changed += string.Equals(a.refill, b.refill, StringComparison.Ordinal) ? 0 : 1;
            changed += Positional(a.counts, b.counts);
            changed += Positional(a.plays, b.plays);
            changed += a.phasePlayBonus != b.phasePlayBonus ? 1 : 0;
            changed += string.Equals(a.phaseRefill ?? "", b.phaseRefill ?? "", StringComparison.Ordinal) ? 0 : 1;
            changed += Positional(a.phaseCounts, b.phaseCounts);
            return changed;
        }

        private static int Positional(int[] a, int[] b) => Positional(a, b, EqualityComparer<int>.Default);

        private static int Positional<T>(T[] a, T[] b, IEqualityComparer<T> comparer)
        {
            a ??= Array.Empty<T>();
            b ??= Array.Empty<T>();
            int changed = 0;
            for (int index = 0; index < Math.Max(a.Length, b.Length); index++)
            {
                if (index >= a.Length || index >= b.Length || !comparer.Equals(a[index], b[index]))
                    changed++;
            }
            return changed;
        }
    }
}

namespace BalanceTuner.Input
{
    /// <summary>
    /// 테마 카드 풀 파일(7-2절): 팩별 카드 id 목록 + 적 덱 제외 목록. 코드에 카드 id를 두지 않으므로 카드 번호 체계가 바뀌어도
    /// 이 파일만 바꾼다. 행 입력 파일 안의 themePools·excludedCards와 같은 형식이고, 있으면 <c>--theme-pools</c>가 그것을 덮어쓴다.
    /// </summary>
    public sealed class ThemePoolFile
    {
        public string Path { get; private set; }
        public string Note { get; private set; }
        public IReadOnlyList<IReadOnlyList<string>> ThemePools { get; private set; }
        public IReadOnlyList<string> ExcludedCards { get; private set; }

        public static ThemePoolFile Load(string path)
        {
            var file = System.Text.Json.JsonSerializer.Deserialize<FileJson>(File.ReadAllText(path), new System.Text.Json.JsonSerializerOptions
            {
                IncludeFields = true,
                ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            if (file?.themePools == null || file.themePools.Length != DeckDraft.PackCount || file.themePools.Any(pool => pool == null || pool.Length == 0))
                throw new InvalidDataException($"Theme pool file '{path}' needs themePools with {DeckDraft.PackCount} non-empty id lists (pack 1~{DeckDraft.PackCount}).");
            var excluded = file.excludedCards ?? Array.Empty<string>();
            var duplicated = excluded.Intersect(file.themePools.SelectMany(pool => pool)).ToArray();
            if (duplicated.Length != 0)
                throw new InvalidDataException($"Theme pool file '{path}': excluded cards are also in a pack pool: {string.Join(", ", duplicated)}.");
            return new ThemePoolFile
            {
                Path = path,
                Note = file.note,
                ThemePools = Array.AsReadOnly(file.themePools.Select(pool => (IReadOnlyList<string>)Array.AsReadOnly(pool)).ToArray()),
                ExcludedCards = Array.AsReadOnly(excluded)
            };
        }

#pragma warning disable CS0649
        private sealed class FileJson { public string note; public string[][] themePools; public string[] excludedCards; }
#pragma warning restore CS0649
    }
}
