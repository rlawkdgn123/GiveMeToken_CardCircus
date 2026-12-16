using System;
using System.Collections.Generic;
using BalanceTuner.Input;

namespace BalanceTuner.Eval
{
    /// <summary>
    /// 축 2b 「카드 스탯」 탐색 설정. 비활성 표시를 유지하고(T105 새 카드 모델 뒤 켬), 범위는 코드에 두지 않고
    /// 입력 설정 파일(<c>input/search_settings.json</c>, 없으면 비활성)의 <c>cardStatRanges</c>에서 읽는 자리만 둔다. 옛 풀 타격 배율 범위(N7·S1·S2 등)는 새 풀에 없는 카드라 코드에 넣지 않는다.
    /// 필드 이름(더하기 값·곱하기 값·조건 기준값·재사용·재굴림 최대 횟수 등)은 나중에 새 효과 필드 기준으로 정하며, 지금 값은 비어 있다.
    /// 한 번에 한 카드 한 숫자만 바꾼다. 켜는 스위치는 코어 지원 뒤 팀장이 지시한다.
    /// </summary>
    public sealed class CardStatAxis
    {
        public const string DisabledReason = "카드 스탯 축: 코어 미지원으로 비활성";

        /// <summary>축 2b 사용 여부. 코어 지원 전에는 항상 false이고, true로 두면 <see cref="EnsureSupported"/>가 막는다.</summary>
        public bool Enabled { get; set; }

        /// <summary>입력 파일에서 읽은 범위(지금은 비어 있음).</summary>
        public IReadOnlyList<CardStatRange> Ranges { get; }

        /// <summary>한 번에 바꾸는 단위: 한 카드의 숫자 하나.</summary>
        public int ChangesPerStep => 1;

        public CardStatAxis(IReadOnlyList<CardStatRange> ranges = null) => Ranges = ranges ?? Array.Empty<CardStatRange>();

        public static CardStatAxis FromSettings(SearchSettingsFile file) => new CardStatAxis(file?.CardStatRanges);

        /// <summary>로그·콘솔용 한 줄.</summary>
        public string StatusLine => $"{DisabledReason} (입력 설정 파일 범위 {Ranges.Count}줄, 값 비어 있음이 기본)";

        /// <summary>코어가 카드 스탯 조정을 지원하기 전에는 켤 수 없다.</summary>
        public void EnsureSupported()
        {
            if (Enabled)
                throw new NotSupportedException(DisabledReason + " — 코어 스탯 조정(T105 새 카드 모델 뒤)이 생기면 켠다.");
        }
    }

    /// <summary>탐색 설정(순회기가 쓴다). 지금은 축 2b 자리만 있다.</summary>
    public sealed class SearchSettings
    {
        public CardStatAxis CardStats { get; set; } = new CardStatAxis();
    }
}
