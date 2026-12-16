using System;
using System.Collections.Generic;
using System.Linq;
using BalanceTuner.Data;
using BalanceTuner.Input;
using Game.Core.Combat;

namespace BalanceTuner.Search
{
    /// <summary>탐색 축(ENEMY_DECK_1 7-2). 값이 작을수록 7-3 변경 우선순위가 앞선다(면 → 덱 → 패턴 → 장수 → 인력).</summary>
    public enum SearchAxis
    {
        Faces,        // 1 면 구성
        DeckCards,    // 2 카드 풀(덱 3~6장). 2b 카드 스탯은 코어 미지원이라 열거하지 않는다
        CardOrder,    // 3b 카드 순서(섞음·덱 순서·연쇄)
        RefillShape,  // 3a 카운트 리필 모양
        PlayShape,    // 3c 장수 모양
        CountValues,  // 4 행동 갯수 K 값
        PlayValues,   // 5 연속 제출 값
        Manpower      // 인력(마지막 수단)
    }

    /// <summary>한 행·한 축만 바꾼 후보. 입력 한 벌은 <see cref="DeckDraft.WithRow"/>로 만든다.</summary>
    public sealed class Candidate
    {
        public int Index { get; internal set; }
        public string Id => "C" + Index.ToString("D5", System.Globalization.CultureInfo.InvariantCulture);
        public SearchAxis Axis { get; }
        public DraftRow Row { get; }
        public string Description { get; }

        /// <summary>7-3 우선순위 묶음(0 면, 1 덱, 2 패턴, 3 장수, 4 인력).</summary>
        public int Priority { get; }

        public Candidate(SearchAxis axis, DraftRow row, string description)
        {
            Axis = axis;
            Row = row;
            Description = description;
            Priority = axis switch
            {
                SearchAxis.Faces => 0,
                SearchAxis.DeckCards => 1,
                SearchAxis.CardOrder or SearchAxis.RefillShape or SearchAxis.PlayShape => 2,
                SearchAxis.CountValues or SearchAxis.PlayValues => 3,
                _ => 4
            };
        }

        public static string AxisName(SearchAxis axis) => axis switch
        {
            SearchAxis.Faces => "1 면",
            SearchAxis.DeckCards => "2 카드 풀",
            SearchAxis.CardOrder => "3b 카드 순서",
            SearchAxis.RefillShape => "3a 리필 모양",
            SearchAxis.PlayShape => "3c 장수 모양",
            SearchAxis.CountValues => "4 행동 갯수",
            SearchAxis.PlayValues => "5 연속 제출",
            _ => "인력"
        };
    }

    /// <summary>
    /// 7-2 탐색 범위대로 기준 입력에서 「한 행의 한 축을 한 번에 한 칸」 바꾼 후보를 결정적으로 나열한다.
    /// 순서: 7-3 우선순위 묶음 → (시드가 0이 아니면 묶음 안에서 시드 고정 섞기, 0이면 행·생성 순서) → 번호 부여.
    /// 같은 기준 입력·같은 시드면 항상 같은 목록이다. 카드 풀·강한 카드 여부는 입력·데이터가 정하고 코드에 카드 id는 없다.
    /// 2b 카드 스탯은 코어 미지원으로 열거하지 않는다.
    /// </summary>
    public sealed class CandidateEnumerator
    {
        private const int MinDeck = 3, MaxDeck = 6, MaxFace = 12, MaxChains = 2;
        private readonly Func<string, bool> isStrong;
        private readonly Func<string, bool> cardExists;

        public CandidateEnumerator(Func<string, bool> isStrongCard, Func<string, bool> cardExists)
        {
            isStrong = isStrongCard ?? throw new ArgumentNullException(nameof(isStrongCard));
            this.cardExists = cardExists ?? throw new ArgumentNullException(nameof(cardExists));
        }

        public IReadOnlyList<Candidate> Enumerate(DeckDraft baseline, int seed)
        {
            var all = new List<Candidate>();
            foreach (var row in baseline.Rows)
            {
                var found = new List<Candidate>();
                Faces(row, found);
                DeckCards(baseline, row, found);
                CardOrder(row, found);
                Refill(row, found);
                Plays(row, found);
                Manpower(row, found);

                var seen = new HashSet<string> { Key(row) };
                foreach (var candidate in found)
                {
                    if (Valid(candidate.Row) && seen.Add(Key(candidate.Row)))
                        all.Add(candidate);
                }
            }

            var ordered = new List<Candidate>(all.Count);
            var rng = new Xorshift((ulong)seed);
            foreach (var group in all.GroupBy(candidate => candidate.Priority).OrderBy(group => group.Key))
            {
                var list = group.ToList();
                if (seed != 0)
                    rng.Shuffle(list);
                ordered.AddRange(list);
            }

            for (int index = 0; index < ordered.Count; index++)
                ordered[index].Index = index + 1;
            return ordered;
        }

        // ───────────── 축 1 면 ─────────────

        private static void Faces(DraftRow row, List<Candidate> found)
        {
            int[][] groups = row.Pack == 2 ? new[] { new[] { 0, 2 }, new[] { 1, 3 } } : new[] { new[] { 0, 1, 2, 3 } };
            for (int g = 0; g < groups.Length; g++)
            {
                var dice = groups[g];
                var current = row.Deck.dice[dice[0]].faces;
                double mean = current.Average();
                for (int face = 0; face < current.Length; face++)
                foreach (int delta in new[] { -1, 1 })
                {
                    var next = (int[])current.Clone();
                    next[face] += delta;
                    if (next[face] < 0 || next[face] > MaxFace || !IsSorted(next))
                        continue;
                    if (Math.Abs(next.Average() - mean) > 0.4 * mean + 1e-9)
                        continue; // 면 평균은 기준의 ±40 % 안
                    if (!ThemeFacesOk(row.Pack, g, next))
                        continue;
                    var changed = Mutate(row, deck =>
                    {
                        foreach (int die in dice)
                            deck.dice[die] = new DieJson { faces = (int[])next.Clone() };
                    });
                    found.Add(new Candidate(SearchAxis.Faces, changed,
                        $"주사위 {string.Join("·", dice.Select(die => die + 1))}번 면 [{string.Join(",", current)}] → [{string.Join(",", next)}]"));
                }
            }
        }

        /// <summary>테마 구성 제약(7-2): 팩 1 홀수 면 개수 1~5, 팩 2 조건 주사위(1·3번) 면 0~3, 팩 3 고른 면(최대 − 최소 ≤ 2).</summary>
        private static bool ThemeFacesOk(int pack, int group, int[] faces)
        {
            switch (pack)
            {
                case 1:
                    int odd = faces.Count(face => face % 2 != 0);
                    return odd >= 1 && odd <= 5;
                case 2:
                    return group != 0 || faces.Max() <= 3;
                case 3:
                    return faces.Max() - faces.Min() <= 2;
                default:
                    return true;
            }
        }

        private static bool IsSorted(int[] values)
        {
            for (int index = 1; index < values.Length; index++)
            {
                if (values[index] < values[index - 1])
                    return false;
            }
            return true;
        }

        // ───────────── 축 2 카드 풀 ─────────────

        private void DeckCards(DeckDraft baseline, DraftRow row, List<Candidate> found)
        {
            var pools = baseline.ThemePools;
            if (pools == null || pools.Count < DeckDraft.PackCount)
                return;
            var pool = pools[row.Pack - 1].Distinct().Where(id => cardExists(id) && !baseline.ExcludedCards.Contains(id)).ToArray();
            var cards = row.Deck.cards;
            void Add(string[] next, string text)
            {
                if (next.Length < MinDeck || next.Length > MaxDeck || next.Any(id => !pools[row.Pack - 1].Contains(id)))
                    return;
                if (!StrongOk(row.Tier, next))
                    return;
                found.Add(new Candidate(SearchAxis.DeckCards, Mutate(row, deck => deck.cards = next), text));
            }

            string Show(string[] list) => "[" + string.Join(" ", list) + "]";
            foreach (string id in pool)
                Add(cards.Append(id).ToArray(), $"덱 {Show(cards)} → {Show(cards.Append(id).ToArray())} (추가 {id})");
            for (int index = 0; index < cards.Length; index++)
            {
                var removed = cards.Where((_, position) => position != index).ToArray();
                Add(removed, $"덱 {Show(cards)} → {Show(removed)} (제거 {cards[index]})");
                foreach (string id in pool.Where(id => id != cards[index]))
                {
                    var replaced = (string[])cards.Clone();
                    replaced[index] = id;
                    Add(replaced, $"덱 {Show(cards)} → {Show(replaced)} (교체 {cards[index]}→{id})");
                }
            }
        }

        /// <summary>강한 카드(S 계열 = 상점 strong 등급): 쉬움 0장, 중간·어려움 1장 이하, 엘리트·보스 제한 없음.</summary>
        private bool StrongOk(EnemyTier tier, string[] cards)
        {
            int strong = cards.Count(isStrong);
            return tier switch
            {
                EnemyTier.Easy => strong == 0,
                EnemyTier.Medium or EnemyTier.Hard => strong <= 1,
                _ => true
            };
        }

        // ───────────── 축 3b 카드 순서 ─────────────

        private static void CardOrder(DraftRow row, List<Candidate> found)
        {
            var deck = row.Deck;
            string other = deck.order == "Shuffle" ? "DeckOrder" : "Shuffle";
            found.Add(new Candidate(SearchAxis.CardOrder, Mutate(row, d => d.order = other), $"카드 순서 {deck.order} → {other}"));

            if (deck.order == "DeckOrder")
            {
                for (int index = 0; index + 1 < deck.cards.Length; index++)
                {
                    if (deck.cards[index] == deck.cards[index + 1])
                        continue;
                    var swapped = (string[])deck.cards.Clone();
                    (swapped[index], swapped[index + 1]) = (swapped[index + 1], swapped[index]);
                    found.Add(new Candidate(SearchAxis.CardOrder, Mutate(row, d => d.cards = swapped),
                        $"덱 순서 [{string.Join(" ", deck.cards)}] → [{string.Join(" ", swapped)}] (위치 {index + 1}·{index + 2} 교환)"));
                }
            }

            var chains = (deck.chains ?? Array.Empty<ChainJson>()).ToList();
            string Show(IEnumerable<ChainJson> list) => "[" + string.Join(", ", list.Select(chain => $"{chain.from}→{chain.to}")) + "]";
            var ids = deck.cards.Distinct().ToArray();
            if (chains.Count < MaxChains)
            {
                foreach (string from in ids.Where(id => chains.All(chain => chain.from != id)))
                foreach (string to in ids.Where(id => id != from))
                {
                    var next = chains.Append(new ChainJson { from = from, to = to }).ToArray();
                    found.Add(new Candidate(SearchAxis.CardOrder, Mutate(row, d => d.chains = next), $"연쇄 {Show(chains)} → {Show(next)} (추가)"));
                }
            }

            for (int index = 0; index < chains.Count; index++)
            {
                var removed = chains.Where((_, position) => position != index).ToArray();
                found.Add(new Candidate(SearchAxis.CardOrder, Mutate(row, d => d.chains = removed), $"연쇄 {Show(chains)} → {Show(removed)} (제거)"));
                foreach (string from in ids)
                foreach (string to in ids.Where(id => id != from))
                {
                    if ((from == chains[index].from && to == chains[index].to) ||
                        chains.Where((_, position) => position != index).Any(chain => chain.from == from))
                        continue;
                    var replaced = chains.ToArray();
                    replaced[index] = new ChainJson { from = from, to = to };
                    found.Add(new Candidate(SearchAxis.CardOrder, Mutate(row, d => d.chains = replaced), $"연쇄 {Show(chains)} → {Show(replaced)} (교체)"));
                }
            }
        }

        // ───────────── 축 3a·4 카운트 리필 ─────────────

        private static void Refill(DraftRow row, List<Candidate> found)
        {
            if (row.Tier == EnemyTier.Boss)
                return; // 보스는 리필 고정 2(팩 3 전환 뒤 1)라 바꾸지 않는다.
            var deck = row.Deck;
            string shape = deck.refill;
            var counts = deck.counts;

            void Add(SearchAxis axis, string nextShape, int[] next, string text)
            {
                if (!RefillOk(nextShape, next, row.Tier))
                    return;
                found.Add(new Candidate(axis, Mutate(row, d => { d.refill = nextShape; d.counts = next; }),
                    $"리필 {Show(shape, counts)} → {Show(nextShape, next)} ({text})"));
            }

            for (int index = 0; index < counts.Length; index++)
            foreach (int delta in new[] { -1, 1 })
            {
                var next = (int[])counts.Clone();
                next[index] += delta;
                Add(SearchAxis.CountValues, shape, next, $"값 {index + 1}번째 {counts[index]}→{next[index]}");
            }

            switch (shape)
            {
                case "Fixed":
                    int k = counts[0];
                    foreach (int other in new[] { k - 1, k + 1 })
                        Add(SearchAxis.RefillShape, "Cycle", new[] { k, other }, "고정 → 순환");
                    Add(SearchAxis.RefillShape, "Decrease", new[] { k, 1 }, "고정 → 감소");
                    break;
                case "Cycle":
                    if (counts.Length == 2)
                    {
                        Add(SearchAxis.RefillShape, "Fixed", new[] { counts[0] }, "순환 → 고정");
                        Add(SearchAxis.RefillShape, "Cycle", new[] { counts[0], counts[1], counts[0] }, "순환 길이 2 → 3");
                    }
                    else if (counts.Length == 3)
                    {
                        Add(SearchAxis.RefillShape, "Cycle", new[] { counts[0], counts[1] }, "순환 길이 3 → 2");
                    }
                    break;
                case "Decrease":
                    Add(SearchAxis.RefillShape, "Fixed", new[] { counts[0] }, "감소 → 고정");
                    break;
            }
        }

        /// <summary>값 1~4, 감소 s 2~4·m 1~2(m &lt; s), 평균 K는 쉬움·중간 2~4, 어려움·엘리트 1~3(감소는 첫 4턴 평균).</summary>
        private static bool RefillOk(string shape, int[] counts, EnemyTier tier)
        {
            if (counts.Any(value => value < 1 || value > 4))
                return false;
            double mean;
            switch (shape)
            {
                case "Fixed":
                    if (counts.Length != 1) return false;
                    mean = counts[0];
                    break;
                case "Cycle":
                    if (counts.Length < 2 || counts.Length > 3) return false;
                    mean = counts.Average();
                    break;
                case "Decrease":
                    if (counts.Length != 2 || counts[0] < 2 || counts[0] > 4 || counts[1] < 1 || counts[1] > 2 || counts[1] >= counts[0])
                        return false;
                    mean = Enumerable.Range(0, 4).Average(turn => Math.Max(counts[1], counts[0] - turn));
                    break;
                default:
                    return false;
            }

            return tier switch
            {
                EnemyTier.Easy or EnemyTier.Medium => mean >= 2 && mean <= 4,
                EnemyTier.Hard or EnemyTier.Elite => mean >= 1 && mean <= 3,
                _ => true
            };
        }

        private static string Show(string shape, int[] counts) => shape switch
        {
            "Fixed" => $"고정 {counts[0]}",
            "Cycle" => $"순환 [{string.Join(",", counts)}]",
            "Decrease" => $"감소 {counts[0]}→{(counts.Length > 1 ? counts[1] : 0)}",
            _ => shape
        };

        // ───────────── 축 3c·5 연속 제출 ─────────────

        private static void Plays(DraftRow row, List<Candidate> found)
        {
            var plays = row.Deck.plays;

            void Add(SearchAxis axis, int[] next, string text)
            {
                if (next.Length < 1 || next.Length > 3 || next.Any(value => value < 1 || value > 3))
                    return;
                found.Add(new Candidate(axis, Mutate(row, d => d.plays = next),
                    $"장수 {Show(plays)} → {Show(next)} ({text})"));
            }

            for (int index = 0; index < plays.Length; index++)
            foreach (int delta in new[] { -1, 1 })
            {
                var next = (int[])plays.Clone();
                next[index] += delta;
                Add(SearchAxis.PlayValues, next, $"값 {index + 1}번째 {plays[index]}→{next[index]}");
            }

            if (plays.Length == 1)
            {
                foreach (int other in new[] { plays[0] - 1, plays[0] + 1 })
                    Add(SearchAxis.PlayShape, new[] { plays[0], other }, "고정 → 순환");
            }
            else if (plays.Length == 2)
            {
                Add(SearchAxis.PlayShape, new[] { plays[0] }, "순환 → 고정");
                Add(SearchAxis.PlayShape, new[] { plays[0], plays[1], plays[0] }, "순환 길이 2 → 3");
            }
            else if (plays.Length == 3)
            {
                Add(SearchAxis.PlayShape, new[] { plays[0], plays[1] }, "순환 길이 3 → 2");
            }

            string Show(int[] values) => values.Length == 1 ? $"고정 {values[0]}" : $"순환 [{string.Join(",", values)}]";
        }

        // ───────────── 인력 ─────────────

        private static void Manpower(DraftRow row, List<Candidate> found)
        {
            int low = (int)Math.Ceiling(row.Manpower * 0.8 - 1e-9);
            int high = (int)Math.Floor(row.Manpower * 1.2 + 1e-9);
            foreach (int delta in new[] { -1, 1 })
            {
                int next = row.Manpower + delta;
                if (next < low || next > high || next < 1)
                    continue;
                var changed = row.Clone();
                changed.Manpower = next;
                found.Add(new Candidate(SearchAxis.Manpower, changed, $"인력 {row.Manpower} → {next}"));
            }
        }

        // ───────────── 공통 ─────────────

        private static DraftRow Mutate(DraftRow row, Action<EnemyDeckJson> change)
        {
            var clone = row.Clone();
            change(clone.Deck);
            return clone;
        }

        /// <summary>코어가 받아들이는 덱인가(연쇄 대상·한 턴 장수 ≤ 덱 장수 등은 코어 검증 그대로).</summary>
        private static bool Valid(DraftRow row)
        {
            try
            {
                return ToolDataLoader.ToDeck("candidate", row.Deck) != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>같은 후보를 한 번만 나열하기 위한 표준형(섞음 덱은 카드 순서를 무시).</summary>
        private static string Key(DraftRow row)
        {
            var deck = row.Deck;
            IEnumerable<string> cards = deck.order == "Shuffle" ? deck.cards.OrderBy(id => id, StringComparer.Ordinal) : deck.cards;
            var chains = (deck.chains ?? Array.Empty<ChainJson>()).Select(chain => chain.from + ">" + chain.to).OrderBy(text => text, StringComparer.Ordinal);
            return string.Join("|", row.Manpower, string.Join(";", deck.dice.Select(die => string.Join(",", die.faces))),
                string.Join(",", cards), deck.order, string.Join(",", chains), deck.refill, string.Join(",", deck.counts),
                string.Join(",", deck.plays), deck.phasePlayBonus, deck.phaseRefill, string.Join(",", deck.phaseCounts ?? Array.Empty<int>()));
        }

        /// <summary>플랫폼·런타임과 무관하게 같은 순서를 내는 시드 고정 난수(xorshift64*).</summary>
        private sealed class Xorshift
        {
            private ulong state;

            public Xorshift(ulong seed) => state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed * 0x9E3779B97F4A7C15UL + 1;

            private ulong Next()
            {
                state ^= state >> 12;
                state ^= state << 25;
                state ^= state >> 27;
                return state * 0x2545F4914F6CDD1DUL;
            }

            public void Shuffle<T>(IList<T> list)
            {
                for (int index = list.Count - 1; index > 0; index--)
                {
                    int other = (int)(Next() % (ulong)(index + 1));
                    (list[index], list[other]) = (list[other], list[index]);
                }
            }
        }
    }
}
