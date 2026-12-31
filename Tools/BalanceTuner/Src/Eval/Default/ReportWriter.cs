using System;
using BalanceTuner.Eval;
using System.Globalization;
using System.Linq;
using System.Text;
using BalanceTuner.Data;
using BalanceTuner.Input;
using Game.App.Simulation;
using Game.Core.Combat;

namespace BalanceTuner.Eval.Default
{
    /// <summary>평가 결과를 보고서용 마크다운 표로 만든다(7-4절 출력 형식 중 기준 결과·다양성·점수).</summary>
    public static class ReportWriter
    {
        public static string Format(ToolDataSet data, EvaluationResult result, CardStatAxis axis = null)
        {
            var text = new StringBuilder();
            var settings = result.Settings;
            text.AppendLine("### 평가 조건");
            text.AppendLine();
            text.AppendLine(Inv($"- 입력: `{RelativePath(data, result.Candidate.Path)}` (적 덱 행 {result.Candidate.Rows.Count}개)"));
            if (!string.IsNullOrWhiteSpace(result.Candidate.Note))
                text.AppendLine("- 입력 note: " + result.Candidate.Note);
            text.AppendLine("- " + (axis ?? new CardStatAxis()).StatusLine + ". 범위는 입력 설정 파일 input/search_settings.json에서 읽는 자리만 있고 코드에 값이 없다(파일이 없으면 비활성). 켜는 스위치는 T105 뒤 지시.");
            text.AppendLine(Inv($"- 상점 코호트 {settings.CohortCount}개(시드 {settings.ShopSeed}), 전투 시드 {settings.BattleSeed}, 칸당 {settings.Trials}전. 칸 {result.Cells.Count}개, 전투 {result.BattleCount:N0}회, 걸린 시간 {result.Elapsed.TotalSeconds:F1}초."));
            text.AppendLine(Inv($"- 결정성 지문(모든 칸의 승수·지표·점수 해시): `{result.Fingerprint()}`"));
            text.AppendLine();

            text.AppendLine("### 판정 요약");
            text.AppendLine();
            text.AppendLine(Inv($"- **{(result.IsEliminated ? "탈락" : "통과")}** — 탈락 사유 {result.Eliminations.Count}건 (보스·일반·이벤트 {result.Eliminations.Count - result.MonotonicityViolations.Count - result.ThemeViolations.Count}, 단조성 {result.MonotonicityViolations.Count}, 테마 {result.ThemeViolations.Count})"));
            text.AppendLine(Inv($"- 점수 {result.Score:F2} (낮을수록 좋음), 초안 대비 바뀐 상수 {result.ChangedConstants}개"));
            text.AppendLine();

            Boss(text, result);
            Easy(text, result);
            Events(text, result);
            Monotonicity(text, result);
            Score(text, result);
            Diversity(text, result);
            Axes(text, result);
            Eliminations(text, result);
            return text.ToString();
        }

        private static void Boss(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 보스 36칸 (9행 × 균등·집중 × L 2.0·3.0)");
            text.AppendLine();
            text.AppendLine("시작 체력은 진입 순서 1·2·3번째에 60·100·160, 상점은 6·12·18회 뒤 빌드(균등·집중). 승률 허용은 L=2.0이 55~85 %, L=3.0이 35 % 이하(탈락선), 점수 목표 구간은 입력 설정 파일(scoring)이 정한다(표의 「점수 목표」 열).");
            text.AppendLine();
            text.AppendLine("| 팩(보스) | 진입 순서 | 상점 | 빌드 | 시작 체력 | L | 승/전체 | 승률 | 점수 목표 | 판정 | 단계 전환 | 평균 받은 피해 |");
            text.AppendLine("| ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | --- | --- | ---: | ---: |");
            foreach (var cell in result.Cells.Values.Where(cell => cell.Key.Tier == EnemyTier.Boss)
                         .OrderBy(cell => cell.Key.Order).ThenBy(cell => cell.Key.Pack).ThenBy(cell => cell.Key.Archetype).ThenBy(cell => cell.Key.LeverageTenths))
            {
                var key = cell.Key;
                var sc = result.Settings.Scoring ?? ScoringSettings.None;
                double rate = cell.WinRate * 100;
                string verdict;
                string target;
                if (key.LeverageTenths == 20)
                {
                    target = sc.Term("bossL2").Interval() + " %";
                    verdict = rate < 55 || rate > 85 ? "탈락" : sc.Term("bossL2").Distance(rate) > 0 ? "구간 밖" : "충족";
                }
                else
                {
                    target = sc.Term("bossL5").Interval() + " %";
                    verdict = rate > 35 ? "탈락" : sc.Term("bossL5").Distance(rate) > 0 ? "구간 밖" : "충족";
                }

                text.AppendLine(Inv($"| {key.Pack} | {key.Order} | {key.Visits} | {Evaluator.ArchetypeName(key.Archetype)} | {key.StartingHealth} | {key.LeverageTenths / 10m:F1} | {cell.Result.Wins}/{cell.Result.Trials} | {rate:F1} % | {target} | {verdict} | {cell.Result.PhaseTransitions} | {cell.Result.MeanIncomingDamage:F2} |"));
            }

            text.AppendLine();
        }

        private static void Easy(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 일반 1번째 쉬움 (테마 3 × L 1.0·3.0, 기본 덱·상점 0)");
            text.AppendLine();
            text.AppendLine("시작 체력은 데이터 JSON의 시작 체력. 탈락선은 L=1.0이 90 % 미만, L=3.0이 80 % 초과(무위험). 점수 목표 구간은 입력 설정 파일(scoring)이 정한다.");
            text.AppendLine();
            text.AppendLine("| 팩 | L | 승/전체 | 승률 | 점수 목표 | 판정 | 평균 받은 피해 |");
            text.AppendLine("| ---: | ---: | ---: | ---: | --- | --- | ---: |");
            foreach (var cell in result.Cells.Values.Where(cell => cell.Key.Tier == EnemyTier.Easy && cell.Key.Archetype == CombatBuildArchetype.BasicOnly)
                         .OrderBy(cell => cell.Key.Pack).ThenBy(cell => cell.Key.LeverageTenths))
            {
                double rate = cell.WinRate * 100;
                var sc = result.Settings.Scoring ?? ScoringSettings.None;
                bool low = cell.Key.LeverageTenths == 10;
                string target = (low ? sc.Term("easyL1") : sc.Term("easyL5")).Interval() + " %";
                string verdict = low ? (rate < 90 ? "탈락" : sc.Term("easyL1").Distance(rate) > 0 ? "구간 밖" : "충족") : (rate > 80 ? "탈락" : sc.Term("easyL5").Distance(rate) > 0 ? "구간 밖" : "충족");
                text.AppendLine(Inv($"| {cell.Key.Pack} | {cell.Key.LeverageTenths / 10m:F1} | {cell.Result.Wins}/{cell.Result.Trials} | {rate:F1} % | {target} | {verdict} | {cell.Result.MeanIncomingDamage:F2} |"));
            }

            text.AppendLine();
        }

        private static void Events(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 이벤트 목표 (테마 3 × 진입 순서 3 × 기본·균등·집중, 그 팩·순서의 「중간」 행, L 1.0)");
            text.AppendLine();
            text.AppendLine("목표 5종을 각각 단독 목표로 봤을 때의 달성률(분모는 전투 전체, 이긴 전투만 달성). 표시: `✗` 탈락선 밖(느슨 55~95, 빡빡 5~45, 오버킬 60~95), `△` 점수 목표 밖(구간은 입력 설정 파일 scoring이 정함).");
            text.AppendLine();
            text.AppendLine("| 팩 | 진입 순서 | 상점 | 빌드 | 승/전체 | 장수 느슨 | 피해 느슨 | 장수 빡빡 | 피해 빡빡 | 오버킬 |");
            text.AppendLine("| ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var cell in result.Cells.Values.Where(cell => cell.Key.Tier == EnemyTier.Medium)
                         .OrderBy(cell => cell.Key.Pack).ThenBy(cell => cell.Key.Order).ThenBy(cell => cell.Key.Archetype))
            {
                var columns = EventGoals.All.Select((goal, index) => EventRate(goal, cell.GoalRate(index) * 100, result.Settings.Scoring ?? ScoringSettings.None));
                text.AppendLine(Inv($"| {cell.Key.Pack} | {cell.Key.Order} | {cell.Key.Visits} | {Evaluator.ArchetypeName(cell.Key.Archetype)} | {cell.Result.Wins}/{cell.Result.Trials} | {string.Join(" | ", columns)} |"));
            }

            text.AppendLine();
        }

        private static string EventRate(string goal, double rate, ScoringSettings scoring)
        {
            string group = EventGoals.Group(goal);
            (double killLow, double killHigh) = group switch
            {
                "느슨" => (55.0, 95.0),
                "빡빡" => (5.0, 45.0),
                _ => (60.0, 95.0)
            };
            string mark = rate < killLow || rate > killHigh ? " ✗" : scoring.Term(Evaluator.EventTermKey(group)).Distance(rate) > 0 ? " △" : "";
            return Inv($"{rate:F1} %{mark}");
        }

        private static void Monotonicity(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 진행 단조성 (압력 P = 턴당 기대 타격 합 E ÷ 평균 K, 눈 균등 정확 계산)");
            text.AppendLine();
            text.AppendLine("카드 한 장의 기대 타격은 1~k번 주사위 모든 면 조합을 `CardEvaluator.Evaluate`로 평균(덱 목록 전체 균등), E = 평균 장수 × 카드 평균. 평균 K는 순환은 평균, 감소는 첫 4턴 평균. 보스 E는 전환 전 기준.");
            text.AppendLine();
            text.AppendLine("| 팩 | 진입 순서 | 등급 | 인력 | 평균 장수 | 카드 평균 타격 | 턴당 E | 평균 K | 압력 P |");
            text.AppendLine("| ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var row in result.Rows)
                text.AppendLine(Inv($"| {row.Row.Pack} | {row.Row.Order} | {DraftRow.TierName(row.Row.Tier)} | {row.Row.Manpower} | {row.Pressure.MeanPlays:F2} | {row.Pressure.MeanCardHit:F3} | {row.Pressure.TurnHit:F2} | {row.Pressure.MeanCount:F2} | {row.Pressure.Pressure:F3} |"));
            text.AppendLine();
            text.AppendLine(result.MonotonicityViolations.Count == 0
                ? "세 조건 모두 만족(테마 교차 포함 위반 0)."
                : Inv($"위반 {result.MonotonicityViolations.Count}건:"));
            foreach (string violation in result.MonotonicityViolations)
                text.AppendLine("- " + violation);
            text.AppendLine();
        }

        private static void Score(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 점수 항별 (낮을수록 좋음) — 파이프라인 시험, 밸런스 판단 아님");
            text.AppendLine();
            text.AppendLine("기획 확정 T117(ENEMY_DECK_1 7-1절): **항 점수 = 그 항 칸·행들의 (구간 밖 거리 ÷ 척도)의 평균(합 아님)**, **점수 = Σ 가중치 × 항 점수 + 변경 가중치 × 변경 개수**. 가중치·척도·목표 구간은 모두 입력 설정 파일(`input/search_settings.json`의 `scoring`)에서 읽고 코드에는 없다. 「거리 합」은 칸·행마다 원래 단위(승률·달성률 %p, 장수·카드 종류 개수, CV·최대 ÷ 평균 값)로 더한 참고값이다.");
            text.AppendLine();
            text.AppendLine("| 항 | 목표 구간 | 가중치 | 척도 | 칸·행 수 | 구간 밖 | 거리 합 | 항 점수(평균 거리 ÷ 척도) | 기여(가중치 × 항 점수) |");
            text.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var item in result.ScoreItems)
            {
                string outside = item.Unmeasured ? EnemyDefenseMetric.Unmeasured : item.OutsideCount.ToString(CultureInfo.InvariantCulture);
                string sum = item.Unmeasured ? EnemyDefenseMetric.Unmeasured : item.Distance.ToString("F2", CultureInfo.InvariantCulture);
                string term = item.Unmeasured ? EnemyDefenseMetric.Unmeasured : item.TermScore.ToString("F3", CultureInfo.InvariantCulture);
                text.AppendLine(Inv($"| {item.Name} | {item.Interval} | {item.Weight:0.##} | {item.Scale:0.##} | {item.Count} | {outside} | {sum} | {term} | {item.Contribution:F3} |"));
            }

            text.AppendLine(Inv($"| **합계** | | | | | | | | **{result.Score:F3}** |"));
            text.AppendLine();
        }

        private static void Diversity(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### T95 다양성 지표 (행별)");
            text.AppendLine();
            text.AppendLine("재는 칸: 보스 행은 균등·L 2.0 칸(보스 36칸 중 하나), 나머지 행은 균등 빌드·그 순서 시작 시점 상점(0·6·12회)·L 1.0·시작 체력 30. 장수 점유율은 적 턴 전체에서 1·2·3·(4=보스 전환 +1)장 낸 턴의 비율. 「장수 종류」는 전투당 실제로 나온 장수 값 수(1·2·3·4장 중 한 번이라도 낸 값)의 평균(`MeanDistinctTurnSizes`).");
            text.AppendLine("지표 열 「" + EnemyDefenseMetric.Name + "」: " + EnemyDefenseMetric.Definition + ". 이 잠정 평가기는 B를 아직 재지 않아 **" + EnemyDefenseMetric.Unmeasured + "**이다(" + EnemyDefenseMetric.WeightNote + "). 열 「" + EnemyDefenseCondition.Name + "」(기획 확정 T115): " + EnemyDefenseCondition.Definition(result.Settings.EnemyDefenseCapRatio) + "를 탈락 조건·지표로 정의만 하고 B를 못 재서 미측정이다(비율은 입력 설정 파일 enemyDefenseCapRatio).");
            text.AppendLine();
            text.AppendLine("| 팩 | 진입 순서 | 등급 | 칸 | 1장 | 2장 | 3장 | 4장 | 장수 종류 | 전투당 카드 종류 | 턴 타격 CV | 최대 S ÷ 평균 S | 턴당 적 방어도(T99) | 적 방어도 한도(T115) |");
            text.AppendLine("| ---: | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var row in result.Rows)
            {
                var d = row.Diversity;
                var key = row.DiversityCell;
                string cell = Inv($"{Evaluator.ArchetypeName(key.Archetype)} L{key.LeverageTenths / 10m:F1} 상점 {key.Visits}");
                text.AppendLine(Inv($"| {row.Row.Pack} | {row.Row.Order} | {DraftRow.TierName(row.Row.Tier)} | {cell} | {d.EnemyTurnCardShare[1] * 100:F1} % | {d.EnemyTurnCardShare[2] * 100:F1} % | {d.EnemyTurnCardShare[3] * 100:F1} % | {d.EnemyTurnCardShare[4] * 100:F1} % | {row.PlayKinds:F2} | {d.MeanDistinctEnemyCards:F2} | {d.TurnHitCv:F2} | {d.MaxOverMeanTurnHit:F2} | {(row.EnemyDefensePerTurn.HasValue ? row.EnemyDefensePerTurn.Value.ToString("F2", CultureInfo.InvariantCulture) : EnemyDefenseMetric.Unmeasured)} | {DefenseLimit(result, row)} |"));
            }

            text.AppendLine();
        }

        /// <summary>T115 한도 열: 「B ≤ 0.3 × E = 한도값 (판정)」. B가 없으면 미측정.</summary>
        private static string DefenseLimit(EvaluationResult result, RowEvaluation row)
        {
            double? ratio = result.Settings.EnemyDefenseCapRatio;
            var status = EnemyDefenseCondition.Check(row.EnemyDefensePerTurn, row.Pressure.TurnHit, ratio);
            string limit = ratio.HasValue ? Inv($"≤ {ratio.Value:0.##} × E = {ratio.Value * row.Pressure.TurnHit:F2}") : "(비율 미지정)";
            string verdict = status == EnemyDefenseStatus.Unmeasured ? EnemyDefenseMetric.Unmeasured : status == EnemyDefenseStatus.Pass ? "충족" : "탈락";
            return limit + " · " + verdict;
        }

        private static void Axes(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 행별 다섯 축 (EnemyAxisSummary)");
            text.AppendLine();
            text.AppendLine("| 팩 | 진입 순서 | 등급 | 인력 | 1 주사위 면 | 2 카드 풀 | 3 행동 패턴 | 4 행동 갯수 | 5 연속 제출 |");
            text.AppendLine("| ---: | ---: | --- | ---: | --- | --- | --- | --- | --- |");
            foreach (var row in result.Rows)
            {
                var axes = EnemyAxisSummary.Describe(row.Enemy);
                text.AppendLine(Inv($"| {row.Row.Pack} | {row.Row.Order} | {DraftRow.TierName(row.Row.Tier)} | {row.Row.Manpower} | {axes.Dice} | {axes.Cards} | {axes.Pattern} | {axes.Count} | {axes.Plays} |"));
            }

            text.AppendLine();
        }

        private static void Eliminations(StringBuilder text, EvaluationResult result)
        {
            text.AppendLine("### 탈락 사유");
            text.AppendLine();
            if (result.Eliminations.Count == 0)
                text.AppendLine("없음.");
            foreach (string reason in result.Eliminations)
                text.AppendLine("- " + reason);
            text.AppendLine();
            if (result.Warnings.Count != 0)
            {
                text.AppendLine("### 경고·미지원");
                text.AppendLine();
                foreach (string warning in result.Warnings)
                    text.AppendLine("- " + warning);
                text.AppendLine();
            }
        }

        private static string RelativePath(ToolDataSet data, string path) =>
            ProjectPaths.Relative(data.ProjectRoot, System.IO.Path.GetFullPath(path));

        private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
    }
}
