using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using BalanceTuner.Data;
using BalanceTuner.Eval;
using BalanceTuner.Eval.Default;
using BalanceTuner.Input;

namespace BalanceTuner
{
    internal static class Program
    {
        private const string Usage =
            "명령:\n" +
            "  summary                         게임 데이터 JSON 4개를 읽어 요약 출력(Unity 로더 결과와 비교용)\n" +
            "  evaluate [옵션]                 [잠정·옛 풀 시험용] 입력 행(기본 새 풀 4-1 발췌 시험 입력)을 기존 평가 구현으로 1회 평가(점수식·탈락은 확정 아님, 교체 대상)\n" +
            "    --input <파일>                 기본 Tools/BalanceTuner/input/new_pool_smoke.json\n" +
            "    --baseline <파일>              변경량 항의 기준(기본: 입력 파일과 같음 = 변경 0)\n" +
            "    --trials <n>                   칸당 전투 수(기본 256, 최종 후보 512)\n" +
            "    --out <폴더>                   결과 폴더(기본 Tools/BalanceTuner/output)\n" +
            "    --check-determinism            같은 입력을 2회 평가해 지문·점수가 같은지 확인\n";

        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            string command = args.Length == 0 ? "help" : args[0];
            try
            {
                switch (command)
                {
                    case "summary":
                        Console.Write(DataSummary.Format(ToolDataLoader.LoadDefault()));
                        return 0;
                    case "evaluate":
                        return Evaluate(args.Skip(1).ToArray());
                    case "enumerate":
                        return SearchCommands.Enumerate(args.Skip(1).ToArray());
                    case "selftest":
                        return SearchCommands.SelfTest(args.Skip(1).ToArray());
                    case "search":
                        return SearchCommands.Search(args.Skip(1).ToArray());
                    default:
                        Console.Write(Usage);
                        return command == "help" ? 0 : 2;
                }
            }
            catch (LegacyInputException exception)
            {
                Console.Error.WriteLine("입력 오류: " + exception.Message);
                return 2;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("오류: " + exception);
                return 1;
            }
        }

        private static int Evaluate(string[] args)
        {
            var data = ToolDataLoader.LoadDefault();
            string root = data.ProjectRoot;
            string toolDir = Path.Combine(root, "Tools", "BalanceTuner");
            string input = Path.Combine(toolDir, "input", "new_pool_smoke.json");
            string baselinePath = null;
            string themePools = null;
            string searchSettingsPath = null;
            string outDir = Path.Combine(toolDir, "output");
            var settings = new EvaluationSettings();
            bool checkDeterminism = false;
            for (int index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--input": input = Path.GetFullPath(args[++index]); break;
                    case "--baseline": baselinePath = Path.GetFullPath(args[++index]); break;
                    case "--trials": settings.Trials = int.Parse(args[++index], CultureInfo.InvariantCulture); break;
                    case "--out": outDir = Path.GetFullPath(args[++index]); break;
                    case "--theme-pools": themePools = Path.GetFullPath(args[++index]); break;
                    case "--search-settings": searchSettingsPath = Path.GetFullPath(args[++index]); break;
                    case "--check-determinism": checkDeterminism = true; break;
                    default: throw new ArgumentException($"알 수 없는 옵션 '{args[index]}'.\n{Usage}");
                }
            }

            Console.WriteLine("== 데이터 요약 ==");
            string summary = DataSummary.Format(data);
            Console.Write(summary);

            var candidate = SearchCommands.RequireCatalogCards(data, SearchCommands.LoadInput(input, themePools));
            Console.WriteLine(SearchCommands.ThemeLine(data, candidate));
            Console.WriteLine("[" + Notice.Banner(candidate.OldPool) + "]");
            Console.WriteLine();
            Console.WriteLine("== 입력 ==");
            var searchFile = SearchCommands.LoadSettings(data, new SearchCommands.Options { SearchSettings = searchSettingsPath });
            settings.EnemyDefenseCapRatio = searchFile.EnemyDefenseCapRatio;
            settings.Scoring = searchFile.Scoring;
            var search = new SearchSettings { CardStats = CardStatAxis.FromSettings(searchFile) };
            search.CardStats.EnsureSupported();
            Console.WriteLine(search.CardStats.StatusLine);
            Console.WriteLine($"{EnemyDefenseCondition.Name}: {EnemyDefenseCondition.Definition(settings.EnemyDefenseCapRatio)} — {EnemyDefenseMetric.Unmeasured}(측정 미구현, 정의만)");
            Console.WriteLine(ProjectPaths.Relative(root, input) + (string.IsNullOrWhiteSpace(candidate.Note) ? "" : "\n  note: " + candidate.Note));
            var baseline = baselinePath == null ? candidate : SearchCommands.RequireCatalogCards(data, DeckDraft.Load(baselinePath));
            var evaluator = new Evaluator(data, settings);
            var result = evaluator.Evaluate(candidate, baseline);
            Console.WriteLine();
            Console.WriteLine($"== 평가 결과 ({result.Cells.Count}칸, 전투 {result.BattleCount:N0}회, {result.Elapsed.TotalSeconds:F1}초) ==");
            Console.WriteLine($"판정: {(result.IsEliminated ? "탈락" : "통과")} (사유 {result.Eliminations.Count}건)  점수: {result.Score:F2}  지문: {result.Fingerprint()}");
            foreach (var item in result.ScoreItems)
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {item.Name}: 항 점수 {item.TermScore:F3}(척도 {item.Scale:0.##}) × {item.Weight:0.##} = {item.Contribution:F3} (구간 밖 {item.OutsideCount}/{item.Count}){(item.Unmeasured ? " 미측정" : "")}"));

            outDir = OutputGuard.Resolve(root, outDir);
            Directory.CreateDirectory(outDir);
            string markdown = Path.Combine(outDir, "evaluate_report.md");
            File.WriteAllText(markdown, "> **" + Notice.Banner(result.Candidate.OldPool) + ".** " + Notice.Detail + "\n\n### 데이터 요약\n\n```text\n" + summary + "```\n\n" + ReportWriter.Format(data, result, search.CardStats), new UTF8Encoding(false));
            string json = Path.Combine(outDir, "evaluate_result.json");
            File.WriteAllText(json, ResultJson(result), new UTF8Encoding(false));
            Console.WriteLine($"출력: {ProjectPaths.Relative(root, markdown)}, {ProjectPaths.Relative(root, json)}");

            if (checkDeterminism)
            {
                var again = new Evaluator(data, settings).Evaluate(SearchCommands.LoadInput(input, themePools), baseline == candidate ? null : DeckDraft.Load(baselinePath));
                bool same = again.Fingerprint() == result.Fingerprint() && again.Score == result.Score &&
                            again.Cells.Values.All(cell => cell.Result.Wins == result.Cells[cell.Key].Result.Wins);
                Console.WriteLine($"결정성: {(same ? "동일" : "다름")} — 1회 지문 {result.Fingerprint()} 점수 {result.Score:R}, 2회 지문 {again.Fingerprint()} 점수 {again.Score:R}");
                return same ? 0 : 3;
            }

            return 0;
        }

        private static string ResultJson(EvaluationResult result)
        {
            var summary = new
            {
                notice = Notice.Banner(result.Candidate.OldPool),
                enemyDefenseCapRatio = result.Settings.EnemyDefenseCapRatio,
                enemyDefenseCondition = EnemyDefenseMetric.Unmeasured,
                eliminated = result.IsEliminated,
                score = result.Score,
                fingerprint = result.Fingerprint(),
                trials = result.Settings.Trials,
                changedConstants = result.ChangedConstants,
                eliminations = result.Eliminations,
                scoreItems = result.ScoreItems.Select(item => new { item.Name, item.Weight, item.Scale, item.Distance, termScore = item.TermScore, item.Contribution, item.Count, item.OutsideCount, item.Unmeasured }),
                rows = result.Rows.Select(row => new
                {
                    row.Row.Pack, row.Row.Order, tier = row.Row.Tier.ToString(), pressure = row.Pressure.Pressure, turnHit = row.Pressure.TurnHit,
                    meanCount = row.Pressure.MeanCount, playKinds = row.PlayKinds, distinctCards = row.Diversity.MeanDistinctEnemyCards,
                    cv = row.Diversity.TurnHitCv, maxOverMean = row.Diversity.MaxOverMeanTurnHit, enemyDefensePerTurn = (double?)row.EnemyDefensePerTurn, enemyDefenseNote = EnemyDefenseMetric.Unmeasured
                }),
                cells = result.Cells.Values.OrderBy(cell => cell.Key.Pack).ThenBy(cell => cell.Key.Order).ThenBy(cell => cell.Key.Tier)
                    .ThenBy(cell => cell.Key.Archetype).ThenBy(cell => cell.Key.LeverageTenths).Select(cell => new
                    {
                        cell.Key.Pack, cell.Key.Order, tier = cell.Key.Tier.ToString(), archetype = cell.Key.Archetype.ToString(),
                        cell.Key.LeverageTenths, cell.Key.Visits, cell.Key.StartingHealth, wins = cell.Result.Wins, trials = cell.Result.Trials,
                        goalMet = cell.GoalMet
                    })
            };
            return JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }
    }
}
