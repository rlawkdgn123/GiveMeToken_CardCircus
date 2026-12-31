using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BalanceTuner.Eval;
using BalanceTuner.Input;

namespace BalanceTuner.Search
{
    /// <summary>평가 한 번의 기록(기준 입력은 Candidate가 null).</summary>
    public sealed class EvaluationRecord
    {
        public int Number { get; set; }
        public Candidate Candidate { get; set; }
        public CandidateEvaluation Result { get; set; }
    }

    /// <summary>순회 결과 요약. 로그 지문이 같으면 같은 순회다.</summary>
    public sealed class SearchSummary
    {
        public int Evaluations { get; set; }
        public int CandidatesTotal { get; set; }
        public int CandidatesSkipped { get; set; }
        public string EvaluatorName { get; set; }
        public long Battles { get; set; }
        public string LogFingerprint { get; set; }
        public int LogEvaluationLines { get; set; }
        public IReadOnlyList<EvaluationRecord> Records { get; set; }
    }

    /// <summary>
    /// 후보를 7-3 우선순위 순서로 평가 경계(<see cref="ICandidateEvaluator"/>)에 넘긴다. 평가 상한(5,000)을 넘기지 않고,
    /// 로그에는 시간·경로 같은 실행마다 달라지는 값을 넣지 않아 같은 입력 → 같은 로그가 나온다.
    /// 순회 중에는 후보를 고르거나 버리지 않는다. 끝난 뒤 <see cref="FinalTable"/>이 평가기가 준 점수로 후보표를 만든다.
    /// 로그·표에는 「파이프라인 시험 — 밸런스 결과 아님」 표기가 붙는다.
    /// </summary>
    public static class SearchRunner
    {
        /// <summary>평가 5,000회 상한(기준 평가 1회 포함).</summary>
        public const int MaxEvaluations = 5000;

        public static SearchSummary Run(DeckDraft baseline, IReadOnlyList<Candidate> candidates, ICandidateEvaluator evaluator,
            int maxEvaluations, int seed, IEnumerable<string> header, TextWriter log)
        {
            if (maxEvaluations < 1 || maxEvaluations > MaxEvaluations)
                throw new ArgumentOutOfRangeException(nameof(maxEvaluations), $"평가 상한은 1~{MaxEvaluations}이다.");

            var text = new StringBuilder();
            void Line(string line) => text.Append(line).Append('\n');
            Line("[" + Notice.Banner(baseline.OldPool) + "]");
            foreach (string line in header)
                Line(line);
            Line($"evaluator={evaluator.Name} seed={seed} max-evaluations={maxEvaluations} candidates={candidates.Count}");
            Line("axis-counts: " + string.Join(", ", candidates.GroupBy(c => c.Axis).OrderBy(g => g.Key)
                .Select(g => $"{Candidate.AxisName(g.Key)}={g.Count()}")));

            var records = new List<EvaluationRecord>();
            var summary = new SearchSummary { CandidatesTotal = candidates.Count, EvaluatorName = evaluator.Name };
            var baseResult = evaluator.Evaluate(baseline, baseline);
            summary.Evaluations = 1;
            summary.Battles += baseResult.Battles;
            records.Add(new EvaluationRecord { Number = 1, Result = baseResult });
            Line(Format(1, "BASE", "기준 입력", "-", baseResult));
            summary.LogEvaluationLines = 1;

            foreach (var candidate in candidates)
            {
                if (summary.Evaluations >= maxEvaluations)
                    break;
                var result = evaluator.Evaluate(baseline.WithRow(candidate.Row), baseline);
                summary.Evaluations++;
                summary.Battles += result.Battles;
                records.Add(new EvaluationRecord { Number = summary.Evaluations, Candidate = candidate, Result = result });
                Line(Format(summary.Evaluations, candidate.Id,
                    $"{Candidate.AxisName(candidate.Axis)} | {candidate.Row.Label}", candidate.Description, result));
                summary.LogEvaluationLines++;
            }

            summary.CandidatesSkipped = candidates.Count - (summary.Evaluations - 1);
            summary.Records = records;
            Line($"done evaluations={summary.Evaluations} skipped-candidates={summary.CandidatesSkipped} battles={summary.Battles}");
            using var sha = SHA256.Create();
            summary.LogFingerprint = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Substring(0, 16);
            Line($"log-fingerprint={summary.LogFingerprint}");
            log.Write(text.ToString());
            return summary;
        }

        private static string Format(int number, string id, string where, string change, CandidateEvaluation result) =>
            string.Create(CultureInfo.InvariantCulture,
                $"#{number:D4} {id} | {where} | {change} | eliminated={(result.Eliminated ? 1 : 0)} score={result.Score:F4} fp={result.Fingerprint} {result.Summary}");
    }

    /// <summary>
    /// 순회가 끝난 뒤의 후보표: 평가기가 준 값으로 탈락하지 않은 후보를 점수 오름차순(같으면 평가 번호 순) 상위 n개 보인다.
    /// 평가기의 점수 의미는 평가기 몫이라 표는 순서만 정한다. 「파이프라인 시험 — 밸런스 결과 아님」 표기가 붙는다.
    /// </summary>
    public static class FinalTable
    {
        public static string Format(SearchSummary summary, string evaluatorName, int top, bool oldPool = false)
        {
            var text = new StringBuilder();
            text.Append("# 후보표 (").Append(Notice.Banner(oldPool)).Append(")\n\n");
            text.Append("> ").Append(Notice.Detail).Append("\n\n");
            text.Append(string.Create(CultureInfo.InvariantCulture,
                $"평가기 `{evaluatorName}`, 평가 {summary.Evaluations}회, 후보 {summary.CandidatesTotal}개 중 {summary.CandidatesSkipped}개 미평가. 표는 탈락하지 않은 후보를 평가기가 준 점수 오름차순으로 상위 {top}개.\n\n"));
            text.Append("| 순위 | 평가 번호 | 후보 | 축 | 행 | 변경 | 점수(평가기 값) | 지문 |\n| ---: | ---: | --- | --- | --- | --- | ---: | --- |\n");
            var ranked = summary.Records.Where(record => record.Candidate != null && !record.Result.Eliminated)
                .OrderBy(record => record.Result.Score).ThenBy(record => record.Number).Take(top).ToArray();
            for (int index = 0; index < ranked.Length; index++)
            {
                var record = ranked[index];
                text.Append(string.Create(CultureInfo.InvariantCulture,
                    $"| {index + 1} | {record.Number} | {record.Candidate.Id} | {Candidate.AxisName(record.Candidate.Axis)} | {record.Candidate.Row.Label} | {record.Candidate.Description} | {record.Result.Score:F4} | {record.Result.Fingerprint} |\n"));
            }

            if (ranked.Length == 0)
                text.Append("| - | - | (탈락하지 않은 후보 없음) | | | | | |\n");
            return text.ToString();
        }
    }

    /// <summary>
    /// 평가한 후보 전부(기준 평가 포함)를 한 줄씩 적는 탭 구분 표(output/search_detail.tsv). 탈락 사유까지 남긴다.
    /// 로그·지문에는 들어가지 않으므로 search_log.txt의 내용과 지문은 이 표가 있어도 같다. 같은 입력·시드면 글자까지 같다.
    /// </summary>
    public static class DetailTable
    {
        public static string Format(SearchSummary summary, string evaluatorName, bool oldPool = false)
        {
            var text = new StringBuilder();
            text.Append("# ").Append(Notice.Banner(oldPool)).Append('\n');
            text.Append("# 평가기 ").Append(evaluatorName).Append(string.Create(CultureInfo.InvariantCulture,
                $", 평가 {summary.Evaluations}회, 후보 {summary.CandidatesTotal}개 중 {summary.CandidatesSkipped}개 미평가. 사유는 ' ; '로 구분.\n"));
            text.Append("평가번호\t후보\t축\t행\t변경(old → new)\t탈락\t점수\t사유수\t지문\t전투\t사유\n");
            foreach (var record in summary.Records)
            {
                var result = record.Result;
                string reasons = string.Join(" ; ", result.Reasons ?? Array.Empty<string>());
                string id = record.Candidate == null ? "BASE" : record.Candidate.Id;
                string axis = record.Candidate == null ? "-" : Candidate.AxisName(record.Candidate.Axis);
                string row = record.Candidate == null ? "기준 입력" : record.Candidate.Row.Label;
                string change = record.Candidate == null ? "-" : record.Candidate.Description;
                text.Append(string.Create(CultureInfo.InvariantCulture,
                    $"{record.Number}\t{id}\t{axis}\t{row}\t{change}\t{(result.Eliminated ? 1 : 0)}\t{result.Score:R}\t{(result.Reasons?.Count ?? 0)}\t{result.Fingerprint}\t{result.Battles}\t{reasons}\n"));
            }

            return text.ToString();
        }
    }
}
