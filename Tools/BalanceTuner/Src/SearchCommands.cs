using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BalanceTuner.Data;
using BalanceTuner.Eval;
using BalanceTuner.Eval.Default;
using BalanceTuner.Input;
using BalanceTuner.Search;
using Game.Core.Shop;

namespace BalanceTuner
{
    /// <summary>enumerate(후보 나열)·search(상한·시드 고정·재현 로그로 평가 경계에 넘기기)·selftest(파이프라인 시험) 명령.</summary>
    internal static class SearchCommands
    {
        public const string Usage =
            "  enumerate [옵션]                7-2 탐색 범위대로 한 행 한 축 변경 후보를 결정적으로 나열(전투 평가 없음)\n" +
            "  search [옵션]                   후보를 7-3 순서로 평가 경계에 넘겨 순회(평가 상한 5,000, 시드 고정, 재현 로그, 최종 후보표)\n" +
            "    --input <파일>                 기준 입력(기본 참고 검증 입력)\n" +
            "    --seed <n>                     후보 섞기 시드(기본 1, 0이면 행·생성 순서 그대로)\n" +
            "    --max-evals <n>                평가 상한(1~5000, 기본 5000, 기준 평가 1회 포함)\n" +
            "    --evaluator benchmark|stub|mock 평가 구현(기본 stub = 전투 없음, benchmark = 잠정 기본 구현(기존 CombatBenchmark, 옛 풀 시험용, 굳히지 않음), mock = 전투 없이 결정적 가짜 점수)\n" +
            "    --top <n>                      최종 후보표 상위 개수(기본 3)\n" +
            "    --trials <n>                   benchmark 칸당 전투 수(기본 256)\n" +
            "    --out <폴더>                   결과 폴더(기본 Tools/BalanceTuner/output)\n" +
            "    --check-reproducible           같은 인자로 2회 돌려 로그가 글자까지 같은지 확인\n" +
            "  selftest [--small-evals <n>] [--out <폴더>]\n" +
            "                                 파이프라인 시험: ① 참고 입력 소규모(기본 200평가) 재현성 단언 ② 모의 평가기로 5,000평가 상한·로그 개수·후보표 단언\n";

        internal sealed class Options
        {
            public string Input;
            public int Seed = 1;
            public int MaxEvals = SearchRunner.MaxEvaluations;
            public string Evaluator = "stub";
            public int Trials = 256;
            public string Out;
            public bool CheckReproducible;
            public int Top = 3;
            public int SmallEvals = 200;
            public string ThemePools;
            public string SearchSettings;
        }

        public static int Enumerate(string[] args)
        {
            var (data, options, baseline, candidates) = Prepare(args);
            string path = Path.Combine(options.Out, "candidates.txt");
            Directory.CreateDirectory(options.Out);
            var text = new StringBuilder();
            text.Append("[" + Notice.Banner(baseline.OldPool) + "]\n");
            text.Append($"input={ProjectPaths.Relative(data.ProjectRoot, options.Input)} seed={options.Seed} candidates={candidates.Count}\n");
            foreach (var candidate in candidates)
                text.Append($"{candidate.Id} | {Candidate.AxisName(candidate.Axis)} | {candidate.Row.Label} | {candidate.Description}\n");
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));

            Console.WriteLine("[" + Notice.Banner(baseline.OldPool) + "]");
            Console.WriteLine($"후보 {candidates.Count}개 (시드 {options.Seed}, 2b 카드 스탯 축: 코어 미지원으로 비활성)");
            foreach (var group in candidates.GroupBy(candidate => candidate.Axis).OrderBy(group => group.Key))
                Console.WriteLine($"  {Candidate.AxisName(group.Key)}: {group.Count()}");
            Console.WriteLine("출력: " + ProjectPaths.Relative(data.ProjectRoot, path));
            return 0;
        }

        public static int Search(string[] args)
        {
            var (data, options, baseline, candidates) = Prepare(args);
            Directory.CreateDirectory(options.Out);
            var first = RunOnce(data, options, baseline, candidates, out string log, out string table);
            string logPath = Path.Combine(options.Out, "search_log.txt");
            string tablePath = Path.Combine(options.Out, "final_candidates.md");
            File.WriteAllText(logPath, log, new UTF8Encoding(false));
            File.WriteAllText(tablePath, table, new UTF8Encoding(false));
            Console.WriteLine("[" + Notice.Banner(baseline.OldPool) + "]");
            Console.WriteLine($"평가 {first.Evaluations}회(상한 {options.MaxEvals}), 후보 {first.CandidatesTotal}개 중 {first.CandidatesSkipped}개 미평가, 전투 {first.Battles:N0}회");
            Console.WriteLine($"로그 지문: {first.LogFingerprint}  출력: {ProjectPaths.Relative(data.ProjectRoot, logPath)}, {ProjectPaths.Relative(data.ProjectRoot, tablePath)}");

            if (options.CheckReproducible)
            {
                var second = RunOnce(data, options, baseline, Enumerate(data, options, baseline), out string again, out string tableAgain);
                bool same = again == log && tableAgain == table;
                Console.WriteLine($"재현: {(same ? "동일" : "다름")} — 1회 {first.LogFingerprint}, 2회 {second.LogFingerprint}");
                return same ? 0 : 3;
            }

            return 0;
        }

        /// <summary>파이프라인 시험. 단언이 하나라도 틀리면 종료 코드 3.</summary>
        public static int SelfTest(string[] args)
        {
            var data = ToolDataLoader.LoadDefault();
            string toolDir = Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner");
            var options = new Options
            {
                Input = Path.Combine(toolDir, "input", "reference_fixture_old_pool.json"),
                Out = Path.Combine(toolDir, "output", "selftest")
            };
            for (int index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--small-evals": options.SmallEvals = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--out": options.Out = Path.GetFullPath(args[++index]); break;
                    default: throw new ArgumentException($"알 수 없는 옵션 '{args[index]}'.");
                }
            }

            options.Out = OutputGuard.Resolve(data.ProjectRoot, options.Out);
            Directory.CreateDirectory(options.Out);
            var baseline = LoadInput(options);
            Console.WriteLine("[" + Notice.Banner(baseline.OldPool) + "]");
            int failures = 0;
            void Check(string name, bool ok, string detail = "")
            {
                Console.WriteLine($"  {(ok ? "PASS" : "FAIL")} {name}{(detail.Length == 0 ? "" : " — " + detail)}");
                if (!ok) failures++;
            }

            Console.WriteLine($"① 참고 검증 입력, 소규모 {options.SmallEvals}평가 재현성(기본 구현, 같은 시드·입력 2회)");
            var first = Enumerate(data, options, baseline);
            var second = Enumerate(data, options, baseline);
            string Listing(IEnumerable<Candidate> list) => string.Join("\n", list.Select(c => $"{c.Id}|{c.Axis}|{c.Row.Label}|{c.Description}"));
            Check("후보 순서 동일(같은 시드 2회)", Listing(first) == Listing(second), $"후보 {first.Count}개");
            Check("시드를 바꾸면 순서가 달라짐(시드 1 ≠ 시드 7)",
                Listing(first) != Listing(new CandidateEnumerator(Strong(data), Exists(data)).Enumerate(baseline, 7)));
            Check("후보는 모두 코어가 받아들이는 덱", first.All(c => ToolDataLoader.ToDeck("t", c.Row.Deck) != null));

            options.Evaluator = "benchmark";
            options.MaxEvals = options.SmallEvals;
            var runA = RunOnce(data, options, baseline, first, out string logA, out string tableA);
            var runB = RunOnce(data, options, baseline, Enumerate(data, options, baseline), out string logB, out string tableB);
            Check("로그가 글자까지 동일(후보 순서·결과 포함)", logA == logB, $"지문 {runA.LogFingerprint} / {runB.LogFingerprint}");
            Check("후보표 동일", tableA == tableB);
            Check($"평가 {options.SmallEvals}회에서 멈춤", runA.Evaluations == options.SmallEvals && runA.LogEvaluationLines == options.SmallEvals);
            File.WriteAllText(Path.Combine(options.Out, "small_search_log.txt"), logA, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(options.Out, "small_final_candidates.md"), tableA, new UTF8Encoding(false));

            Console.WriteLine("③ 출력 안전장치(게임 데이터·Assets에는 쓰지 않음)");
            Check("--out이 Assets/3.Resources 아래면 거부", Rejects(data.ProjectRoot, "Assets/3.Resources/Balance"));
            Check("--out이 Tools/BalanceTuner/output 밖이면 거부", Rejects(data.ProjectRoot, "Document/Programming"));
            Check("--out이 Tools/BalanceTuner/output 안이면 허용", !Rejects(data.ProjectRoot, "Tools/BalanceTuner/output/x"));

            Console.WriteLine("④ 테마 카드 풀은 파일에서 읽음(코드 상수 없음) · 턴당 적 방어도(T99) 자리");
            string tempPoolsPath = Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner", "input", "theme_pools_temp_5digit.json");
            var temp = ThemePoolFile.Load(tempPoolsPath);
            var tempDraft = baseline.WithThemes(temp);
            var tempCandidates = Enumerate(data, options, tempDraft);
            Check("임시안 5자리 풀 파일 읽기(팩 9·9·8개, 제외 4개)",
                temp.ThemePools.Select(pool => pool.Count).SequenceEqual(new[] { 9, 9, 8 }) && temp.ExcludedCards.Count == 4);
            Check("카탈로그에 없는 새 id는 로그에 표시되고 덱 후보에서 빠짐(코드 수정 없이 파일만 교체)",
                ThemeLine(data, tempDraft).Contains("10007") && ThemeLine(data, tempDraft).Contains("missing-from-catalog=[") &&
                tempCandidates.All(c => c.Axis != SearchAxis.DeckCards));
            string customPath = Path.Combine(options.Out, "theme_pools_selftest.json");
            File.WriteAllText(customPath, "{\"note\":\"selftest\",\"themePools\":[[\"basic\",\"N1\",\"N2\",\"N4\",\"N5\",\"S3\"],[\"basic\",\"N1\",\"N2\",\"S2\",\"S3\"],[\"basic\",\"N4\",\"N7\",\"S1\"]],\"excludedCards\":[\"N6\"]}", new UTF8Encoding(false));
            var custom = baseline.WithThemes(ThemePoolFile.Load(customPath));
            var customCandidates = Enumerate(data, options, custom);
            Check("파일의 제외 목록(N6)은 덱 후보에 새로 들어가지 않음",
                customCandidates.All(c => c.Row.Deck.cards.Count(id => id == "N6") <= baseline.Find(c.Row.Pack, c.Row.Order, c.Row.Tier).Deck.cards.Count(id => id == "N6")));
            Check("풀 파일을 바꾸면 후보가 바뀜(코드 수정 없음)", customCandidates.Count != first.Count || Listing(customCandidates) != Listing(first));
            var probe = new Evaluator(data, new EvaluationSettings { Trials = 32 }).Evaluate(baseline, baseline);
            Check("턴당 적 방어도(T99): 모든 행 미측정, 가중치 0 항목 존재",
                probe.Rows.All(row => row.EnemyDefensePerTurn == null) &&
                probe.ScoreItems.Any(item => item.Name.StartsWith(EnemyDefenseMetric.Name, StringComparison.Ordinal) && item.Weight == 0 && item.Contribution == 0));

            Console.WriteLine("⑤ 축 2b 카드 스탯 범위: 입력 설정 파일(search_settings.json)에서 읽는 자리만(코드에 값 없음), 비활성");
            var defaultSettings = LoadSettings(data, options);
            Check("기본 설정 파일의 카드 스탯 범위는 비어 있고 축은 꺼져 있음",
                defaultSettings.CardStatRanges.Count == 0 && !CardStatAxis.FromSettings(defaultSettings).Enabled);
            Check("설정 파일이 없으면 빈 설정 = 비활성", SearchSettingsFile.LoadIfExists(Path.Combine(options.Out, "no_such_settings.json")).CardStatRanges.Count == 0);
            string rangesPath = Path.Combine(options.Out, "search_settings_selftest.json");
            File.WriteAllText(rangesPath, "{\"cardStatRanges\":[{\"card\":\"*\",\"field\":\"test_field\",\"min\":1,\"max\":3,\"step\":1}]}", new UTF8Encoding(false));
            var ranged = SearchSettingsFile.Load(rangesPath);
            Check("설정 파일의 cardStatRanges를 읽음(필드 이름은 파일이 정함)",
                ranged.CardStatRanges.Count == 1 && ranged.CardStatRanges[0].field == "test_field" && ranged.CardStatRanges[0].max == 3);
            Check("켜면 코어 미지원으로 거부", Throws2(() => new CardStatAxis(ranged.CardStatRanges) { Enabled = true }.EnsureSupported()));
            Check("후보 열거는 카드 스탯 범위가 있어도 스탯 후보를 만들지 않음(열거 입력에 범위가 없음)", Enumerate(data, options, baseline).Count == first.Count);

            Console.WriteLine("⑥ 적 방어도 한도(T115): B ≤ 비율 × E, 비율은 입력 설정 파일에서 읽음, 지금은 미측정(정의만)");
            Check("비율 0.3을 설정 파일(enemyDefenseCapRatio)에서 읽음", defaultSettings.EnemyDefenseCapRatio == 0.3);
            Check("설정 파일이 없으면 비율 미지정(조건 미적용)", SearchSettingsFile.LoadIfExists(Path.Combine(options.Out, "no_such_settings.json")).EnemyDefenseCapRatio == null);
            Check("B 없음(옛 카드 모델) → 미측정", EnemyDefenseCondition.Check(null, 10, 0.3) == EnemyDefenseStatus.Unmeasured);
            Check("B = 0.3 × E → 충족", EnemyDefenseCondition.Check(3.0, 10, 0.3) == EnemyDefenseStatus.Pass);
            Check("B > 0.3 × E → 위반(탈락 조건)", EnemyDefenseCondition.Check(3.1, 10, 0.3) == EnemyDefenseStatus.Violation);
            var defenseProbe = new Evaluator(data, new EvaluationSettings { Trials = 32, EnemyDefenseCapRatio = defaultSettings.EnemyDefenseCapRatio, Scoring = defaultSettings.Scoring }).Evaluate(baseline, baseline);
            Check("평가 출력에 미측정 표기, 탈락 판정에는 쓰이지 않음",
                defenseProbe.Warnings.Any(w => w.Contains("T115") && w.Contains("0.3") && w.Contains("45/45행 미측정")) &&
                !defenseProbe.Eliminations.Any(reason => reason.StartsWith("방어도", StringComparison.Ordinal)));

            Console.WriteLine("⑦ 점수 척도(T117): 항 점수 = (구간 밖 거리 ÷ 척도)의 평균, 점수 = Σ 가중치 × 항 점수 + 변경 가중치 × 변경 개수, 값은 전부 입력 설정 파일");
            var scoring = defaultSettings.Scoring;
            Check("설정 파일에서 12개 항과 변경 가중치 0.05를 읽음", scoring.terms.Count == 12 && scoring.changeWeight == 0.05);
            Check("척도: 승률·달성률 10, 장수 종류 1, 카드 종류 1, CV 0.1, 최대 S÷평균 S 0.5",
                new[] { "bossL2", "bossL5", "easyL1", "easyL5", "eventLoose", "eventTight", "eventOverkill" }.All(key => scoring.Term(key).scale == 10) &&
                scoring.Term("playKinds").scale == 1 && scoring.Term("distinctCards").scale == 1 &&
                scoring.Term("turnHitCv").scale == 0.1 && scoring.Term("maxOverMean").scale == 0.5);
            Check("가중치: 보스 L2·L5 1.0, 일반 쉬움 1.0, 이벤트 0.5, 다양성 각 0.3, 적 방어도 막힌 피해 0.3",
                scoring.Term("bossL2").weight == 1.0 && scoring.Term("bossL5").weight == 1.0 && scoring.Term("easyL1").weight == 1.0 &&
                scoring.Term("eventLoose").weight == 0.5 && scoring.Term("eventOverkill").weight == 0.5 &&
                scoring.Term("playKinds").weight == 0.3 && scoring.Term("maxOverMean").weight == 0.3 && scoring.Term("blockedDamageRatio").weight == 0.3);
            Check("항 점수는 평균(합 아님): 거리 합 30·칸 3·척도 10 → 1.0", Math.Abs(new ScoreItem("x", 1, 10, 30, 3, 1, "").TermScore - 1.0) < 1e-12);
            Check("변경 개수: 4개 × 0.05 = 0.2", Math.Abs(new ScoreItem("c", 0.05, 1, 4, 1, 1, "").Contribution - 0.2) < 1e-12);
            var scoreProbe = new Evaluator(data, new EvaluationSettings { Trials = 32, Scoring = scoring }).Evaluate(baseline, baseline);
            Check("점수 = 항 기여의 합(가중치 × 항 점수) + 변경", Math.Abs(scoreProbe.Score - scoreProbe.ScoreItems.Sum(item => item.Weight * item.TermScore)) < 1e-12);
            Check("적 방어도에 막힌 피해 비율 항은 미측정(정의만): 점수 0, 가중치·척도·목표는 파일 값(0.3·5·≤20)",
                scoreProbe.ScoreItems.Any(item => item.Name.StartsWith("적 방어도에 막힌", StringComparison.Ordinal) && item.Unmeasured &&
                    item.Contribution == 0 && item.Weight == 0.3 && item.Scale == 5 && item.Interval.Contains("20")));
            var noScoring = new Evaluator(data, new EvaluationSettings { Trials = 32 }).Evaluate(baseline, baseline);
            Check("점수 설정이 없으면 점수 0·경고(코드에 기본값 없음)", noScoring.Score == 0 && noScoring.Warnings.Any(w => w.Contains("점수 설정")));

            Console.WriteLine("② 모의 평가기(전투 없음)로 5,000평가 상한");
            var synthetic = new List<Candidate>();
            for (int copy = 0; synthetic.Count < 6000; copy++)
            foreach (var candidate in first)
            {
                if (synthetic.Count == 6000) break;
                synthetic.Add(new Candidate(candidate.Axis, candidate.Row, candidate.Description + (copy == 0 ? "" : $" (모의 반복 {copy})")));
            }
            for (int index = 0; index < synthetic.Count; index++)
                synthetic[index].Index = index + 1;
            var header = new[] { "mock cap test (synthetic 6000 candidates)" };
            string MockRun(int cap, out SearchSummary summary)
            {
                var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
                summary = SearchRunner.Run(baseline, synthetic, new MockCandidateEvaluator(), cap, 1, header, writer);
                return writer.ToString();
            }

            string capLog = MockRun(SearchRunner.MaxEvaluations, out var cap);
            string capLog2 = MockRun(SearchRunner.MaxEvaluations, out var cap2);
            int evalLines = capLog.Split('\n').Count(line => line.StartsWith("#", StringComparison.Ordinal));
            string capTable = FinalTable.Format(cap, new MockCandidateEvaluator().Name, 3, baseline.OldPool);
            Check("상한(5,000)에서 멈춤", cap.Evaluations == SearchRunner.MaxEvaluations, $"평가 {cap.Evaluations}회");
            Check("로그의 평가 줄 수 = 5,000(기준 1 + 후보 4,999)", evalLines == 5000 && cap.LogEvaluationLines == 5000, $"줄 {evalLines}");
            Check("미평가 후보 수 = 6,000 − 4,999", cap.CandidatesSkipped == 1001, $"미평가 {cap.CandidatesSkipped}");
            Check("같은 입력 2회 로그 동일", capLog == capLog2, $"지문 {cap.LogFingerprint} / {cap2.LogFingerprint}");
            Check("로그 맨 위에 「" + Notice.Banner(baseline.OldPool) + "」 표기", capLog.StartsWith("[" + Notice.Banner(baseline.OldPool) + "]", StringComparison.Ordinal) && (!baseline.OldPool || capLog.Contains(Notice.OldPool)));
            Check("마지막 후보표 생성(상위 3행, 탈락 제외, 점수 오름차순)",
                capTable.Count(c => c == '\n') > 0 && capTable.Contains("| 1 |") && capTable.Contains("| 3 |") && !capTable.Contains("| 4 |") &&
                capTable.Contains(Notice.Text));
            Check("5,001회 요청은 거부됨", Throws(() => MockRun(5001, out _)));
            Check("0회 요청은 거부됨", Throws(() => MockRun(0, out _)));
            File.WriteAllText(Path.Combine(options.Out, "mock_cap_log.txt"), capLog, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(options.Out, "mock_cap_final_candidates.md"), capTable, new UTF8Encoding(false));

            Console.WriteLine(failures == 0 ? "selftest 통과 — " + Notice.Text : $"selftest 실패 {failures}건 — " + Notice.Text);
            Console.WriteLine("출력: " + ProjectPaths.Relative(data.ProjectRoot, options.Out));
            return failures == 0 ? 0 : 3;
        }

        /// <summary>탐색 설정 파일(--search-settings, 기본 input/search_settings.json). 파일이 없으면 빈 설정 = 카드 스탯 축 비활성.</summary>
        internal static SearchSettingsFile LoadSettings(ToolDataSet data, Options options) =>
            SearchSettingsFile.LoadIfExists(options.SearchSettings ?? System.IO.Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner", "input", SearchSettingsFile.DefaultFileName));

        /// <summary>기준 입력을 읽고, --theme-pools 파일이 있으면 테마 카드 풀·제외 목록을 그 파일로 바꾼다.</summary>
        internal static DeckDraft LoadInput(string input, string themePoolsPath)
        {
            var draft = DeckDraft.Load(input);
            return themePoolsPath == null ? draft : draft.WithThemes(ThemePoolFile.Load(themePoolsPath));
        }

        private static DeckDraft LoadInput(Options options) => LoadInput(options.Input, options.ThemePools);

        /// <summary>테마 풀 출처·내용 한 줄(로그·콘솔용). 카탈로그에 없는 id는 따로 적는다(열거기는 그 id를 덱 후보에서 뺀다).</summary>
        internal static string ThemeLine(ToolDataSet data, DeckDraft draft)
        {
            if (draft.ThemePools == null)
                return "theme-pools: (none — theme check skipped)";
            var all = draft.ThemePools.SelectMany(pool => pool).Concat(draft.ExcludedCards).Distinct().ToArray();
            var missing = all.Where(id => id != data.Combat.BaseCard.Id && data.Shop.CardLookup(id) == null).ToArray();
            return "theme-pools: " + string.Join(" / ", draft.ThemePools.Select((pool, index) => $"pack{index + 1}=[{string.Join(" ", pool)}]")) +
                   $" excluded=[{string.Join(" ", draft.ExcludedCards)}] missing-from-catalog=[{string.Join(" ", missing)}]";
        }

        private static bool Rejects(string root, string relative)
        {
            try
            {
                OutputGuard.Resolve(root, Path.Combine(root, relative));
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }

        private static bool Throws2(Action action)
        {
            try
            {
                action();
                return false;
            }
            catch (NotSupportedException)
            {
                return true;
            }
        }

        private static bool Throws(Action action)
        {
            try
            {
                action();
                return false;
            }
            catch (ArgumentOutOfRangeException)
            {
                return true;
            }
        }

        private static ICandidateEvaluator MakeEvaluator(ToolDataSet data, string name, EvaluationSettings settings) => name switch
        {
            "stub" => new StubCandidateEvaluator(),
            "mock" => new MockCandidateEvaluator(),
            _ => new CombatBenchmarkCandidateEvaluator(new Evaluator(data, settings))
        };

        private static SearchSummary RunOnce(ToolDataSet data, Options options, DeckDraft baseline,
            IReadOnlyList<Candidate> candidates, out string log, out string table)
        {
            var settings = new EvaluationSettings { Trials = options.Trials };
            settings.EnemyDefenseCapRatio = LoadSettings(data, options).EnemyDefenseCapRatio;
            settings.Scoring = LoadSettings(data, options).Scoring;
            var evaluator = MakeEvaluator(data, options.Evaluator, settings);
            var header = new[]
            {
                "balance-tuner search log (no timestamps; same input + same arguments => same log)",
                Notice.Detail,
                $"input={ProjectPaths.Relative(data.ProjectRoot, options.Input)} note={baseline.Note}",
                string.Create(CultureInfo.InvariantCulture,
                    $"battle: cohort={settings.CohortCount} trials={settings.Trials} shop-seed={settings.ShopSeed} battle-seed={settings.BattleSeed}"),
                ThemeLine(data, baseline),
                CardStatAxis.FromSettings(LoadSettings(data, options)).StatusLine,
                $"enemy-defense-cap(T115): {EnemyDefenseCondition.Definition(settings.EnemyDefenseCapRatio)} — {EnemyDefenseMetric.Unmeasured}(옛 카드 모델, 정의만)"
            };
            var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            var summary = SearchRunner.Run(baseline, candidates, evaluator, options.MaxEvals, options.Seed, header, writer);
            log = writer.ToString();
            table = FinalTable.Format(summary, evaluator.Name, options.Top, baseline.OldPool);
            return summary;
        }

        private static (ToolDataSet, Options, DeckDraft, IReadOnlyList<Candidate>) Prepare(string[] args)
        {
            var data = ToolDataLoader.LoadDefault();
            string toolDir = Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner");
            var options = new Options
            {
                Input = Path.Combine(toolDir, "input", "reference_fixture_old_pool.json"),
                Out = Path.Combine(toolDir, "output")
            };
            for (int index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--input": options.Input = Path.GetFullPath(args[++index]); break;
                    case "--seed": options.Seed = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--max-evals": options.MaxEvals = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--evaluator": options.Evaluator = args[++index]; break;
                    case "--trials": options.Trials = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--out": options.Out = Path.GetFullPath(args[++index]); break;
                    case "--top": options.Top = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--theme-pools": options.ThemePools = Path.GetFullPath(args[++index]); break;
                    case "--search-settings": options.SearchSettings = Path.GetFullPath(args[++index]); break;
                    case "--check-reproducible": options.CheckReproducible = true; break;
                    default: throw new ArgumentException($"알 수 없는 옵션 '{args[index]}'.");
                }
            }

            if (options.Evaluator != "benchmark" && options.Evaluator != "stub" && options.Evaluator != "mock")
                throw new ArgumentException("--evaluator는 benchmark, stub, mock 중 하나다.");
            options.Out = OutputGuard.Resolve(data.ProjectRoot, options.Out);
            var baseline = LoadInput(options);
            return (data, options, baseline, Enumerate(data, options, baseline));
        }

        private static Func<string, bool> Strong(ToolDataSet data) => id =>
            data.Shop.Settings.Shop.Cards?.Products.Any(product => product.Card.Id == id && product.Tier == ShopCardTier.Strong) == true;

        private static Func<string, bool> Exists(ToolDataSet data) => id =>
            id == data.Combat.BaseCard.Id || data.Shop.CardLookup(id) != null;

        private static IReadOnlyList<Candidate> Enumerate(ToolDataSet data, Options options, DeckDraft baseline) =>
            new CandidateEnumerator(Strong(data), Exists(data)).Enumerate(baseline, options.Seed);
    }
}
