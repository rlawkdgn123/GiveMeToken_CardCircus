using System;
using System.Collections.Generic;
using System.Linq;
using BalanceTuner.Input;
using Game.App.Simulation;
using Game.Core.Combat;

namespace BalanceTuner.Eval.Default
{
    /// <summary>평가 조건 상수(ENEMY_DECK_1 7절). 시드는 기존 벤치마크와 같다.</summary>
    public sealed class EvaluationSettings
    {
        public int CohortCount { get; set; } = 8;

        /// <summary>칸당 전투 수(탐색 중 256, 최종 후보 512).</summary>
        public int Trials { get; set; } = 256;

        public int ShopSeed { get; set; } = 20261214;
        public int BattleSeed { get; set; } = 138149;

        /// <summary>진입 순서 1·2·3번째 보스 전투의 시작 체력(BossEventBenchmarkMenu와 같다).</summary>
        public int[] BossStartingHealth { get; set; } = { 60, 100, 160 };

        public int[] BossLeverageTenths { get; set; } = { 20, 30 };
        public int[] EasyLeverageTenths { get; set; } = { 10, 30 };

        public int MaxParallelism { get; set; } = Math.Max(1, Environment.ProcessorCount);

        /// <summary>T115 적 방어도 한도 비율(입력 설정 파일). null이면 조건 비율 미지정(미적용).</summary>
        public double? EnemyDefenseCapRatio { get; set; }

        /// <summary>점수 설정(T117, 입력 설정 파일 scoring). 가중치·척도·목표를 모두 여기서 읽는다.</summary>
        public ScoringSettings Scoring { get; set; } = ScoringSettings.None;
    }

    /// <summary>한 칸의 전투 조건. 같은 조건이면 결과가 같으므로 칸 하나를 여러 항이 공유한다.</summary>
    public readonly record struct CellKey(int Pack, int Order, EnemyTier Tier, CombatBuildArchetype Archetype,
        int LeverageTenths, int Visits, int StartingHealth);

    public static class EventGoals
    {
        public static readonly string[] All =
        {
            Game.Core.Events.EventGoalKind.CardsLoose, Game.Core.Events.EventGoalKind.DamageLoose,
            Game.Core.Events.EventGoalKind.CardsTight, Game.Core.Events.EventGoalKind.DamageTight,
            Game.Core.Events.EventGoalKind.Overkill
        };

        public static string Group(string goal) => goal switch
        {
            Game.Core.Events.EventGoalKind.CardsLoose or Game.Core.Events.EventGoalKind.DamageLoose => "느슨",
            Game.Core.Events.EventGoalKind.CardsTight or Game.Core.Events.EventGoalKind.DamageTight => "빡빡",
            _ => "오버킬"
        };
    }

    /// <summary>한 칸의 결과: 벤치마크 결과 + 이벤트 목표 5종 각각을 단독 목표로 봤을 때의 달성 횟수.</summary>
    public sealed class CellResult
    {
        public CellKey Key { get; }
        public CombatBenchmarkResult Result { get; }

        /// <summary><see cref="EventGoals.All"/> 순서의 단독 목표 달성 횟수(승리한 전투만 센다, 분모는 전체 전투).</summary>
        public IReadOnlyList<int> GoalMet { get; }

        public double WinRate => (double)Result.Wins / Result.Trials;
        public double GoalRate(int goalIndex) => (double)GoalMet[goalIndex] / Result.Trials;

        /// <summary>전투당 실제로 나온 턴당 장수 값 수의 평균(커밋된 `CombatBenchmarkResult.MeanDistinctTurnSizes`를 읽기 전용으로 씀).</summary>
        public double MeanDistinctTurnSizes { get; }

        public CellResult(CellKey key, CombatBenchmarkResult result, int[] goalMet, double meanDistinctTurnSizes = 0)
        {
            Key = key;
            Result = result;
            GoalMet = goalMet;
            MeanDistinctTurnSizes = meanDistinctTurnSizes;
        }
    }

    /// <summary>행 하나의 요약: 압력과 T95 다양성 지표(그 행의 다양성 칸에서).</summary>
    public sealed class RowEvaluation
    {
        public DraftRow Row { get; }
        public EnemyDefinition Enemy { get; }
        public RowPressure Pressure { get; }
        public CellKey DiversityCell { get; }
        public CombatBenchmarkResult Diversity { get; }

        /// <summary>전투당 실제로 나온 턴당 장수 값 수의 평균(MeanDistinctTurnSizes).</summary>
        public double PlayKinds { get; }

        /// <summary>턴당 적 방어도(T99). null = 미측정(지금 평가기는 모의, 코어에 방어도 없음).</summary>
        public double? EnemyDefensePerTurn { get; }

        public RowEvaluation(DraftRow row, EnemyDefinition enemy, RowPressure pressure, CellKey diversityCell, CombatBenchmarkResult diversity, double playKinds)
        {
            PlayKinds = playKinds;
            Row = row;
            Enemy = enemy;
            Pressure = pressure;
            DiversityCell = diversityCell;
            Diversity = diversity;
        }
    }

    public sealed class ScoreItem
    {
        public string Name { get; }
        public double Weight { get; }

        /// <summary>척도(T117): 거리를 이 값으로 나눠 항 점수를 만든다.</summary>
        public double Scale { get; }

        /// <summary>구간 밖 거리의 합(칸·행마다 더한 원래 단위 값, 표시용).</summary>
        public double Distance { get; }

        public int Count { get; }
        public int OutsideCount { get; }
        public string Interval { get; }

        /// <summary>미측정 항(정의만). 점수에 0으로 들어간다.</summary>
        public bool Unmeasured { get; }

        /// <summary>항 점수 = 칸·행들의 (구간 밖 거리 ÷ 척도)의 평균(합 아님, T117).</summary>
        public double TermScore => Unmeasured || Count == 0 ? 0 : Distance / Scale / Count;

        public double Contribution => Weight * TermScore;

        public ScoreItem(string name, double weight, double scale, double distance, int count, int outsideCount, string interval,
            bool unmeasured = false)
        {
            Name = name;
            Weight = weight;
            Scale = scale <= 0 ? 1 : scale;
            Distance = distance;
            Count = count;
            OutsideCount = outsideCount;
            Interval = interval;
            Unmeasured = unmeasured;
        }
    }

    public sealed class EvaluationResult
    {
        public DeckDraft Candidate { get; set; }
        public EvaluationSettings Settings { get; set; }
        public IReadOnlyDictionary<CellKey, CellResult> Cells { get; set; }
        public IReadOnlyList<RowEvaluation> Rows { get; set; }
        public IReadOnlyList<string> Eliminations { get; set; }
        public IReadOnlyList<string> MonotonicityViolations { get; set; }
        public IReadOnlyList<string> ThemeViolations { get; set; }
        public IReadOnlyList<string> Warnings { get; set; }
        public IReadOnlyList<ScoreItem> ScoreItems { get; set; }
        public int ChangedConstants { get; set; }
        public int BattleCount { get; set; }
        public TimeSpan Elapsed { get; set; }

        public bool IsEliminated => Eliminations.Count != 0;
        public double Score => ScoreItems.Sum(item => item.Contribution);

        /// <summary>결정성 확인용 지문: 모든 칸의 승수·지표와 점수.</summary>
        public string Fingerprint()
        {
            var text = new System.Text.StringBuilder();
            foreach (var cell in Cells.Values.OrderBy(cell => cell.Key.Pack).ThenBy(cell => cell.Key.Order)
                         .ThenBy(cell => cell.Key.Tier).ThenBy(cell => cell.Key.Archetype)
                         .ThenBy(cell => cell.Key.LeverageTenths))
            {
                var result = cell.Result;
                text.Append(System.FormattableString.Invariant(
                    $"{cell.Key}|{result.Wins}/{result.Trials}|{result.Defeats}|{result.TotalCardsSubmitted}|{result.TotalIncomingDamage}|{result.EnemyTurns}|{result.PhaseTransitions}|{result.MeanDistinctEnemyCards:R}|{cell.MeanDistinctTurnSizes:R}|{result.TurnHitCv:R}|{result.MaxOverMeanTurnHit:R}|{string.Join(",", cell.GoalMet)}\n"));
            }

            foreach (var row in Rows)
                text.Append(System.FormattableString.Invariant($"{row.Row.Key}|{row.Pressure.Pressure:R}\n"));
            text.Append(System.FormattableString.Invariant($"score={Score:R}|elim={Eliminations.Count}|mono={MonotonicityViolations.Count}\n"));
            using var sha = System.Security.Cryptography.SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text.ToString()))).Substring(0, 16);
        }
    }
}
