using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BalanceTuner.Input
{
    /// <summary>
    /// 축 2b 카드 스탯 범위 한 줄(입력 설정 파일 search_settings.json의 cardStatRanges). 필드 이름은 새 효과 필드 기준으로
    /// 기획이 7-2절을 다시 쓴 뒤 정한다(예: 더하기 값·곱하기 값·조건 기준값·재사용·재굴림 최대 횟수). 지금은 자리만 있고 값은 비어 있다.
    /// </summary>
    public sealed class CardStatRange
    {
        /// <summary>카드 id 또는 "*"(전체).</summary>
        public string card;

        /// <summary>바꿀 수 있는 스탯 필드 이름(나중에 정함).</summary>
        public string field;

        public double? min;
        public double? max;
        public double? step;
    }

    /// <summary>
    /// 탐색 설정 입력 파일(기본 <c>Tools/BalanceTuner/input/search_settings.json</c>, <c>--search-settings</c>로 지정). 파일이 없으면
    /// 설정은 비어 있고 카드 스탯 축은 비활성이다. 코드에는 범위 값이 없다.
    /// </summary>
    public sealed class SearchSettingsFile
    {
        public const string DefaultFileName = "search_settings.json";

        public string Path { get; private set; }
        public string Note { get; private set; }
        public IReadOnlyList<CardStatRange> CardStatRanges { get; private set; } = Array.Empty<CardStatRange>();

        /// <summary>T115 적 방어도 한도 비율(B ≤ 비율 × E, 파일의 enemyDefenseCapRatio). 없으면 null = 조건 비율 미지정.</summary>
        public double? EnemyDefenseCapRatio { get; private set; }

        /// <summary>점수 설정(T117, 파일의 scoring). 없으면 빈 설정(점수 0).</summary>
        public ScoringSettings Scoring { get; private set; } = ScoringSettings.None;

        /// <summary>파일 없음 = 빈 설정(카드 스탯 축 비활성).</summary>
        public static SearchSettingsFile Empty => new SearchSettingsFile();

        public static SearchSettingsFile LoadIfExists(string path) => path != null && File.Exists(path) ? Load(path) : Empty;

        public static SearchSettingsFile Load(string path)
        {
            var file = JsonSerializer.Deserialize<FileJson>(File.ReadAllText(path), new JsonSerializerOptions
            {
                IncludeFields = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            return new SearchSettingsFile
            {
                Path = path,
                Note = file?.note,
                CardStatRanges = Array.AsReadOnly((file?.cardStatRanges ?? Array.Empty<CardStatRange>()).ToArray()),
                EnemyDefenseCapRatio = file?.enemyDefenseCapRatio,
                Scoring = file?.scoring ?? ScoringSettings.None
            };
        }

#pragma warning disable CS0649
        private sealed class FileJson { public string note; public CardStatRange[] cardStatRanges; public double? enemyDefenseCapRatio; public ScoringSettings scoring; }
#pragma warning restore CS0649
    }
}

namespace BalanceTuner.Input
{
    /// <summary>
    /// 점수 항 하나의 설정(입력 설정 파일 scoring.terms). 가중치·척도·목표 구간은 모두 파일이 정하고 코드에 값이 없다(기획 확정 T117).
    /// 항 점수 = 그 항 칸·행들의 (구간 밖 거리 ÷ 척도)의 평균.
    /// </summary>
    public sealed class ScoreTermSetting
    {
        public double weight;
        public double scale = 1;

        /// <summary>목표 구간 하한·상한(없으면 그쪽은 열려 있음).</summary>
        public double? low;
        public double? high;

        /// <summary>등급(Easy·Medium·Hard·Elite·Boss)별 하한·상한 덮어쓰기.</summary>
        public Dictionary<string, double> lowByTier;
        public Dictionary<string, double> highByTier;

        /// <summary>미측정 항(옛 카드 모델로 못 잼). 점수에 0으로 들어가고 출력에 「미측정」으로 표시한다.</summary>
        public bool unmeasured;

        public string note;

        public double? LowFor(string tier) => tier != null && lowByTier != null && lowByTier.TryGetValue(tier, out double value) ? value : low;
        public double? HighFor(string tier) => tier != null && highByTier != null && highByTier.TryGetValue(tier, out double value) ? value : high;

        /// <summary>목표 구간 밖 거리(구간 안이면 0).</summary>
        public double Distance(double value, string tier = null)
        {
            double? lo = LowFor(tier), hi = HighFor(tier);
            if (lo.HasValue && value < lo.Value) return lo.Value - value;
            if (hi.HasValue && value > hi.Value) return value - hi.Value;
            return 0;
        }

        /// <summary>기본 구간 + 등급별 덮어쓰기 설명(점수 표 표시용).</summary>
        public string IntervalFull()
        {
            var tiers = (lowByTier?.Keys ?? Enumerable.Empty<string>()).Concat(highByTier?.Keys ?? Enumerable.Empty<string>()).Distinct().ToArray();
            return Interval() + (tiers.Length == 0 ? "" : " (" + string.Join(", ", tiers.Select(tier => tier + " " + Interval(tier))) + ")");
        }

        public string Interval(string tier = null)
        {
            double? lo = LowFor(tier), hi = HighFor(tier);
            string F(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (lo.HasValue && hi.HasValue) return $"{F(lo.Value)}~{F(hi.Value)}";
            if (lo.HasValue) return $"{F(lo.Value)} 이상";
            if (hi.HasValue) return $"{F(hi.Value)} 이하";
            return "(목표 없음)";
        }
    }

    /// <summary>점수 설정: 항별 설정 + 변경 개수 가중치. 점수 = Σ 가중치 × 항 점수 + 변경 가중치 × 변경 개수(T117).</summary>
    public sealed class ScoringSettings
    {
        public double changeWeight;
        public Dictionary<string, ScoreTermSetting> terms = new Dictionary<string, ScoreTermSetting>();

        /// <summary>점수 설정이 없을 때: 모든 가중치 0(점수 0). 값을 코드에 두지 않는다.</summary>
        public static ScoringSettings None => new ScoringSettings();

        public bool IsEmpty => terms.Count == 0;

        /// <summary>항 설정. 파일에 없으면 가중치 0·목표 없음인 빈 항(그 항은 점수에 기여하지 않는다).</summary>
        public ScoreTermSetting Term(string key) =>
            terms.TryGetValue(key, out var term) ? term : new ScoreTermSetting { weight = 0, scale = 1, note = "설정 파일에 없음" };
    }
}
