using System.Globalization;
using BalanceTuner.Input;

namespace BalanceTuner.Eval.Default
{
    // 이 폴더(Eval/Default)는 잠정 기본 구현이다: 옛 풀 45행 시험용이며 점수식·탈락 판정을 굳히지 않는다(교체 대상).
    /// <summary>
    /// 기본 구현: 기존 <see cref="Evaluator"/>(CombatBenchmark를 부르는 평가기)를 경계 뒤에 둔 것. 점수식·탈락 판정은
    /// 확정 전이고 새 카드 모델·새 풀 뒤에 다시 짠다. 교체 가능.
    /// </summary>
    public sealed class CombatBenchmarkCandidateEvaluator : ICandidateEvaluator
    {
        private readonly Evaluator evaluator;

        public CombatBenchmarkCandidateEvaluator(Evaluator evaluator) => this.evaluator = evaluator;

        public string Name => "combat-benchmark(provisional, old-pool test only)";

        public CandidateEvaluation Evaluate(DeckDraft candidate, DeckDraft baseline)
        {
            var result = evaluator.Evaluate(candidate, baseline);
            return new CandidateEvaluation
            {
                Eliminated = result.IsEliminated,
                Score = result.Score,
                Battles = result.BattleCount,
                Reasons = result.Eliminations,
                Fingerprint = result.Fingerprint(),
                Summary = string.Create(CultureInfo.InvariantCulture,
                    $"eliminations={result.Eliminations.Count} score={result.Score:F4}")
            };
        }
    }

    /// <summary>전투를 돌리지 않는 스텁. 순회기·로그·상한만 검증할 때 쓴다.</summary>
    public sealed class StubCandidateEvaluator : ICandidateEvaluator
    {
        public string Name => "stub";

        public CandidateEvaluation Evaluate(DeckDraft candidate, DeckDraft baseline) => new CandidateEvaluation
        {
            Eliminated = false,
            Score = baseline == null ? 0 : ChangeCounter.Count(baseline, candidate),
            Summary = "stub",
            Fingerprint = "stub",
            Battles = 0
        };
    }
}
