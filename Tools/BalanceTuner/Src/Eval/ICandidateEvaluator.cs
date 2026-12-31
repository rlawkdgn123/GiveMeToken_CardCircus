using System;
using System.Collections.Generic;
using BalanceTuner.Input;

namespace BalanceTuner.Eval
{
    /// <summary>
    /// 후보 평가 경계. 순회기는 이 인터페이스 하나만 안다. 점수식·탈락 판정은 구현이 정하고 여기서는 확정하지 않는다
    /// (T105 새 카드 모델과 새 풀 ENEMY_DECK_1 뒤 다시 짠다). 구현은 같은 입력이면 같은 결과를 내야 한다(재현).
    /// </summary>
    public interface ICandidateEvaluator
    {
        /// <summary>로그에 남는 구현 이름.</summary>
        string Name { get; }

        /// <summary>후보 입력 한 벌을 평가한다. baseline은 변경량 비교용(없으면 null).</summary>
        CandidateEvaluation Evaluate(DeckDraft candidate, DeckDraft baseline);
    }

    /// <summary>평가 경계가 돌려주는 값. 시간·경로처럼 실행마다 달라지는 값은 넣지 않는다(재현 출력).</summary>
    public sealed class CandidateEvaluation
    {
        public bool Eliminated { get; set; }

        /// <summary>구현이 정한 점수(낮을수록 좋다는 약속도 구현 몫). 스텁은 0.</summary>
        public double Score { get; set; }

        /// <summary>로그에 한 줄로 남는 요약(구현 정의).</summary>
        public string Summary { get; set; } = "";

        /// <summary>같은 입력 → 같은 값이어야 하는 지문.</summary>
        public string Fingerprint { get; set; } = "";

        /// <summary>쓴 전투 수(스텁은 0).</summary>
        public long Battles { get; set; }

        /// <summary>탈락 사유(탈락하지 않았으면 비어 있음). 로그·지문에는 들어가지 않고 search_detail.tsv에만 쓴다.</summary>
        public IReadOnlyList<string> Reasons { get; set; } = Array.Empty<string>();
    }
}
