using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BalanceTuner.Data;
using BalanceTuner.Eval;
using BalanceTuner.Eval.Default;
using BalanceTuner.Input;
using BalanceTuner.Search;
using Game.Core.Combat;
using Game.Core.Shop;

namespace BalanceTuner
{
    /// <summary>enumerate(후보 나열)·search(상한·시드 고정·재현 로그로 평가 경계에 넘기기)·selftest(파이프라인 시험) 명령.</summary>
    internal static class SearchCommands
    {
        public const string Usage =
            "  enumerate [옵션]                7-2 탐색 범위대로 한 행 한 축 변경 후보를 결정적으로 나열(전투 평가 없음)\n" +
            "  search [옵션]                   후보를 7-3 순서로 평가 경계에 넘겨 순회(평가 상한 5,000, 시드 고정, 재현 로그, 최종 후보표)\n" +
            "    --input <파일>                 기준 입력(기본 input/new_pool_smoke.json = 새 풀 4-1 발췌 시험 입력)\n" +
            "    --seed <n>                     후보 섞기 시드(기본 1, 0이면 행·생성 순서 그대로)\n" +
            "    --max-evals <n>                평가 상한(1~5000, 기본 5000, 기준 평가 1회 포함)\n" +
            "    --evaluator benchmark|stub|mock 평가 구현(기본 stub = 전투 없음, benchmark = 잠정 기본 구현(기존 CombatBenchmark, 옛 풀 시험용, 굳히지 않음), mock = 전투 없이 결정적 가짜 점수)\n" +
            "    --top <n>                      최종 후보표 상위 개수(기본 3)\n" +
            "    --trials <n>                   benchmark 칸당 전투 수(기본 256)\n" +
            "    --out <폴더>                   결과 폴더(기본 Tools/BalanceTuner/output)\n" +
            "    --check-reproducible           같은 인자로 2회 돌려 로그가 글자까지 같은지 확인\n" +
            "  selftest [--small-evals <n>] [--out <폴더>] [--boundaries-only]   (--boundaries-only: 입력 픽스처 없이 덱 하한 경계만)\n" +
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
            public int SmallEvals = 20;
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
            string detailPath = Path.Combine(options.Out, "search_detail.tsv");
            string detail = DetailTable.Format(first, first.EvaluatorName, baseline.OldPool);
            File.WriteAllText(detailPath, detail, new UTF8Encoding(false));
            Console.WriteLine("[" + Notice.Banner(baseline.OldPool) + "]");
            Console.WriteLine($"평가 {first.Evaluations}회(상한 {options.MaxEvals}), 후보 {first.CandidatesTotal}개 중 {first.CandidatesSkipped}개 미평가, 전투 {first.Battles:N0}회");
            Console.WriteLine($"로그 지문: {first.LogFingerprint}  출력: {ProjectPaths.Relative(data.ProjectRoot, logPath)}, {ProjectPaths.Relative(data.ProjectRoot, tablePath)}, {ProjectPaths.Relative(data.ProjectRoot, detailPath)}");

            if (options.CheckReproducible)
            {
                var second = RunOnce(data, options, baseline, Enumerate(data, options, baseline), out string again, out string tableAgain);
                bool same = again == log && tableAgain == table && DetailTable.Format(second, second.EvaluatorName, baseline.OldPool) == detail;
                Console.WriteLine($"재현: {(same ? "동일" : "다름")} — 1회 {first.LogFingerprint}, 2회 {second.LogFingerprint}");
                return same ? 0 : 3;
            }

            return 0;
        }

        /// <summary>파이프라인 시험. 단언이 하나라도 틀리면 종료 코드 3.</summary>
        public static int SelfTest(string[] args)
        {
            var data = ToolDataLoader.LoadDefault();
            bool boundariesOnly = false;
            string toolDir = Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner");
            var options = new Options
            {
                Input = Path.Combine(toolDir, "input", "new_pool_smoke.json"),
                Trials = 16,
                Out = Path.Combine(toolDir, "output", "selftest")
            };
            for (int index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--small-evals": options.SmallEvals = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--out": options.Out = Path.GetFullPath(args[++index]); break;
                    case "--boundaries-only": boundariesOnly = true; break;
                    default: throw new ArgumentException($"알 수 없는 옵션 '{args[index]}'.");
                }
            }

            int failures = 0;
            void Check(string name, bool ok, string detail = "")
            {
                Console.WriteLine($"  {(ok ? "PASS" : "FAIL")} {name}{(detail.Length == 0 ? "" : " — " + detail)}");
                if (!ok) failures++;
            }

            if (boundariesOnly)
            {
                // 입력 픽스처를 읽지 않고 ⑧ 덱 하한 경계만 돌린다(파일을 쓰지 않는다).
                Console.WriteLine("[" + Notice.Text + "]");
                BoundaryChecks(data, Check);
                Console.WriteLine(failures == 0 ? "경계 시험 통과 — " + Notice.Text : $"경계 시험 실패 {failures}건 — " + Notice.Text);
                return failures == 0 ? 0 : 3;
            }

            options.Out = OutputGuard.Resolve(data.ProjectRoot, options.Out);
            Directory.CreateDirectory(options.Out);
            var baseline = RequireCatalogCards(data, LoadInput(options));
            Console.WriteLine("[" + Notice.Banner(baseline.OldPool) + "]");

            Console.WriteLine($"① 새 풀 4-1 발췌 시험 입력, 소규모 {options.SmallEvals}평가 재현성(기본 구현, 같은 시드·입력 2회)");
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
            Check("임시안의 5자리 id는 모두 새 카탈로그에 있음(로그 missing-from-catalog=[])",
                ThemeLine(data, tempDraft).Contains("missing-from-catalog=[]"), ThemeLine(data, tempDraft));
            string customPath = Path.Combine(options.Out, "theme_pools_selftest.json");
            File.WriteAllText(customPath, "{\"note\":\"selftest\",\"themePools\":[[\"10000\",\"10007\",\"20008\",\"30101\",\"99999\"],[\"10000\",\"20201\",\"20203\",\"20007\",\"20204\",\"30401\"],[\"10000\",\"30000\",\"40000\",\"40003\"]],\"excludedCards\":[\"20106\"]}", new UTF8Encoding(false));
            var custom = baseline.WithThemes(ThemePoolFile.Load(customPath));
            var customCandidates = Enumerate(data, options, custom);
            Check("카탈로그에 없는 id(99999)는 로그에 표시되고 덱 후보에서 빠짐(코드 수정 없이 파일만 교체)",
                ThemeLine(data, custom).Contains("99999") && ThemeLine(data, custom).Contains("missing-from-catalog=[") &&
                customCandidates.All(c => !c.Row.Deck.cards.Contains("99999")));
            Check("파일의 제외 목록(20106)은 덱 후보에 새로 들어가지 않음",
                customCandidates.All(c => c.Row.Deck.cards.Count(id => id == "20106") <= baseline.Find(c.Row.Pack, c.Row.Order, c.Row.Tier).Deck.cards.Count(id => id == "20106")));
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
            Check("B 없음(측정 미구현) → 미측정", EnemyDefenseCondition.Check(null, 10, 0.3) == EnemyDefenseStatus.Unmeasured);
            Check("B = 0.3 × E → 충족", EnemyDefenseCondition.Check(3.0, 10, 0.3) == EnemyDefenseStatus.Pass);
            Check("B > 0.3 × E → 위반(탈락 조건)", EnemyDefenseCondition.Check(3.1, 10, 0.3) == EnemyDefenseStatus.Violation);
            var defenseProbe = new Evaluator(data, new EvaluationSettings { Trials = 32, EnemyDefenseCapRatio = defaultSettings.EnemyDefenseCapRatio, Scoring = defaultSettings.Scoring }).Evaluate(baseline, baseline);
            Check("평가 출력에 미측정 표기, 탈락 판정에는 쓰이지 않음",
                defenseProbe.Warnings.Any(w => w.Contains("T115") && w.Contains("0.3") && w.Contains($"{baseline.Rows.Count}/{baseline.Rows.Count}행 미측정")) &&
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

            BoundaryChecks(data, Check);

            Console.WriteLine(failures == 0 ? "selftest 통과 — " + Notice.Text : $"selftest 실패 {failures}건 — " + Notice.Text);
            Console.WriteLine("출력: " + ProjectPaths.Relative(data.ProjectRoot, options.Out));
            return failures == 0 ? 0 : 3;
        }

        /// <summary>
        /// ⑧ 새 드로우 규칙의 덱 하한(T105-D): 하한 = 시작 손패 + 1 = <see cref="BattleSetup.MinimumDeckSize"/>(코어 함수 하나를 시작 덱 검사와 카드 제거 최소 덱 검사가 같이 쓴다).
        /// 입력 픽스처와 무관하게 게임 데이터 JSON 텍스트를 메모리에서만 바꿔 로더에 넣는다(파일은 쓰지 않는다).
        /// </summary>
        private static void BoundaryChecks(ToolDataSet data, Action<string, bool, string> report)
        {
            void check(string name, bool ok, string detail = "") => report(name, ok, detail);
            var documentOptions = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            string Source(string suffix) => Path.Combine(data.ProjectRoot, data.SourceFiles.Single(path => path.EndsWith(suffix, StringComparison.Ordinal)));
            string balance = Path.Combine(data.ProjectRoot, "Assets", "3.Resources", "Balance");
            var combatNode = File.ReadAllText(Source("CombatBalance.json"));
            var shopText = File.ReadAllText(Source("ShopSimulation.json"));
            int hand = data.Combat.BattleSetup.OpeningHandCount;
            long lower = BattleSetup.MinimumDeckSize(hand);          // 표시용 하한(long, 코어 v2). 비교는 IsDeckTooSmall만 쓴다.
            int tooSmall = hand;                                      // deckSize ≤ 시작 손패 = 모자람(코어 IsDeckTooSmall 기준값)
            int enough = checked((int)lower);                         // 하한 = 허용되는 가장 작은 장수

            // 예외 체인 전체 글자(로더가 InvalidDataException으로 감싸므로 안쪽까지 본다).
            string Failure(Action action)
            {
                try
                {
                    action();
                    return null;
                }
                catch (Exception exception)
                {
                    var text = new StringBuilder();
                    for (var inner = exception; inner != null; inner = inner.InnerException)
                        text.Append(inner.GetType().Name).Append(": ").Append(inner.Message).Append(" | ");
                    return text.ToString();
                }
            }

            Console.WriteLine($"⑧ 덱 하한 = 시작 손패 + 1 (시작 손패 {hand} → 하한 {lower}, 코어 BattleSetup.MinimumDeckSize 호출)");
            check("코어 함수: 시작 손패 4 → 하한 5", hand == 4 && lower == 5, $"손패 {hand}, 하한 {lower}");
            check("코어 v2 비교 함수: IsDeckTooSmall(손패, 손패)=true · IsDeckTooSmall(하한, 손패)=false, 손패가 int.MaxValue여도 넘치지 않고 MinimumDeckSize는 long",
                BattleSetup.IsDeckTooSmall(tooSmall, hand) && !BattleSetup.IsDeckTooSmall(enough, hand) &&
                BattleSetup.IsDeckTooSmall(1, int.MaxValue) && BattleSetup.MinimumDeckSize(int.MaxValue) == (long)int.MaxValue + 1);

            string MinimumDeck(int size)
            {
                var node = JsonNode.Parse(shopText, documentOptions: documentOptions);
                node["cardRemoval"]["minimumDeckSize"] = size;
                return Failure(() => ToolDataLoader.LoadShop(node.ToJsonString(), "memory shop", balance, data.Combat));
            }

            string rejectedMinimum = MinimumDeck(tooSmall);
            check("최소 덱 4 거부(코어 SimulationDataLoader와 같은 문구: opening hand + 1 (5))",
                rejectedMinimum != null && rejectedMinimum.StartsWith("InvalidDataException", StringComparison.Ordinal) &&
                rejectedMinimum.Contains($"Card removal minimum deck size {tooSmall} is below the opening hand + 1 ({lower})"), rejectedMinimum ?? "거부되지 않음");
            string allowedMinimum = MinimumDeck(enough);
            check("최소 덱 5 허용", allowedMinimum == null, allowedMinimum ?? "");

            string StartingDeck(int count)
            {
                var node = JsonNode.Parse(combatNode, documentOptions: documentOptions);
                node["battleSetup"]["startingDeck"] = new JsonArray(Enumerable.Range(0, count).Select(index => (JsonNode)JsonValue.Create(index % 2 == 0 ? "10000" : "10100")).ToArray());
                return Failure(() => ToolDataLoader.LoadCombat(node.ToJsonString(), "memory combat", data.Combat.Cards));
            }

            string rejectedDeck = StartingDeck(tooSmall);
            check("시작 덱 4장 거부(BattleSetup 생성자, 튜너에 따로 검사 없음)",
                rejectedDeck != null && rejectedDeck.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) &&
                rejectedDeck.Contains($"The starting deck ({tooSmall}) needs at least the opening hand + 1 ({lower}) cards"), rejectedDeck ?? "거부되지 않음");
            string allowedDeck = StartingDeck(enough);
            check("시작 덱 5장 허용", allowedDeck == null, allowedDeck ?? "");

            // 후보 트리의 실제 CardSet1.json·CombatBalance.json(메모리 변경 없음): 기본 카드 조회와 시작 덱.
            Console.WriteLine("⑨ 실데이터 카탈로그 조회(CardSet1.json·CombatBalance.json)");
            var basic0 = data.CardLookup("10000");
            var basic1 = data.CardLookup("10100");
            check("10000·10100이 카탈로그에서 조회되고 IsBasic", basic0 != null && basic1 != null && basic0.IsBasic && basic1.IsBasic,
                $"{basic0?.Id} {basic1?.Id}");
            check("기본 카드는 이 둘뿐(IsBasic 카드 = 10000·10100)",
                data.Combat.Cards.Where(card => card.IsBasic).Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal)
                    .SequenceEqual(new[] { "10000", "10100" }));
            check("시작 덱 = 10000×3 + 10100×3 (6장, 데이터 순서)",
                data.Combat.BattleSetup.StartingDeck.SequenceEqual(new[] { "10000", "10000", "10000", "10100", "10100", "10100" }),
                string.Join(" ", data.Combat.BattleSetup.StartingDeck));
            check("카탈로그 밖 id는 null(옛 id basic·N1 등)", data.CardLookup("basic") == null && data.CardLookup("N1") == null);

            // 옛 카드 모델용 입력은 조용히 후보를 탈락시키지 않고 안내와 함께 멈춘다(명시로 넘겼을 때).
            Console.WriteLine("⑩ 옛 카드 모델용 입력(reference_fixture_old_pool.json)은 안내와 함께 멈춤");
            string oldFixture = Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner", "input", "reference_fixture_old_pool.json");
            string loadMessage = null;
            try { DeckDraft.Load(oldFixture); }
            catch (LegacyInputException exception) { loadMessage = exception.Message; }
            check("옛 픽스처(oldPool)를 --input/--baseline으로 넘기면 「옛 카드 모델용 입력」 안내로 멈춤",
                loadMessage != null && loadMessage.Contains("옛 카드 모델용 입력") && loadMessage.Contains("new_pool_smoke.json"), loadMessage ?? "멈추지 않음");
            string unflagged = Path.Combine(Path.GetTempPath(), "balance_tuner_old_ids_selftest.json");
            string requireMessage = null;
            try
            {
                File.WriteAllText(unflagged, File.ReadAllText(oldFixture).Replace("\"oldPool\": true", "\"oldPool\": false"), new UTF8Encoding(false));
                RequireCatalogCards(data, DeckDraft.Load(unflagged));
            }
            catch (LegacyInputException exception) { requireMessage = exception.Message; }
            finally { File.Delete(unflagged); }
            check("oldPool 표시가 없어도 카탈로그에 없는 카드 id가 있으면 같은 안내로 멈춤(후보를 조용히 빼지 않음)",
                requireMessage != null && requireMessage.Contains("basic") && requireMessage.Contains("N1") && requireMessage.Contains("카탈로그"), requireMessage ?? "멈추지 않음");
            check("새 시험 입력(new_pool_smoke.json)은 통과",
                RequireCatalogCards(data, DeckDraft.Load(Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner", "input", "new_pool_smoke.json"))).Rows.Count == 6);
        }

        /// <summary>탐색 설정 파일(--search-settings, 기본 input/search_settings.json). 파일이 없으면 빈 설정 = 카드 스탯 축 비활성.</summary>
        internal static SearchSettingsFile LoadSettings(ToolDataSet data, Options options) =>
            SearchSettingsFile.LoadIfExists(options.SearchSettings ?? System.IO.Path.Combine(data.ProjectRoot, "Tools", "BalanceTuner", "input", SearchSettingsFile.DefaultFileName));

        /// <summary>입력 행의 카드 id가 모두 현재 카탈로그에 있어야 한다. 없으면(옛 카드 모델용 입력 등) 후보를 조용히 탈락시키지 않고 멈춘다.</summary>
        internal static DeckDraft RequireCatalogCards(ToolDataSet data, DeckDraft draft)
        {
            var unknown = draft.Rows.SelectMany(row => row.Deck.cards).Distinct(StringComparer.Ordinal)
                .Where(id => data.CardLookup(id) == null).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (unknown.Length != 0)
                throw new LegacyInputException($"입력 '{draft.Path}'의 적 덱 카드 id {string.Join(", ", unknown)}가 현재 카탈로그(CardSet1.json)에 없다. 옛 카드 모델용 입력이거나 id 오류다. 새 풀 입력(예: Tools/BalanceTuner/input/new_pool_smoke.json)을 넘겨라.");
            return draft;
        }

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
            var missing = all.Where(id => data.CardLookup(id) == null).ToArray();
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
                $"enemy-defense-cap(T115): {EnemyDefenseCondition.Definition(settings.EnemyDefenseCapRatio)} — {EnemyDefenseMetric.Unmeasured}(측정 미구현, 정의만)"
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
                Input = Path.Combine(toolDir, "input", "new_pool_smoke.json"),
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
            var baseline = RequireCatalogCards(data, LoadInput(options));
            return (data, options, baseline, Enumerate(data, options, baseline));
        }

        private static Func<string, bool> Strong(ToolDataSet data) => id =>
            data.Shop.Settings.Shop.Cards?.Products.Any(product => product.Card.Id == id && product.Tier == ShopCardTier.Strong) == true;

        private static Func<string, bool> Exists(ToolDataSet data) => id =>
            data.CardLookup(id) != null;

        private static IReadOnlyList<Candidate> Enumerate(ToolDataSet data, Options options, DeckDraft baseline) =>
            new CandidateEnumerator(Strong(data), Exists(data)).Enumerate(baseline, options.Seed);
    }
}
