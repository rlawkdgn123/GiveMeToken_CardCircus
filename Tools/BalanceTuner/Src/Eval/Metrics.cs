namespace BalanceTuner.Eval
{
    /// <summary>
    /// 턴당 적 방어도(T99) 지표 자리. 정의·출력 열만 두고 가중치 0이다(첫 측정 뒤 기획이 정함).
    /// 지금 평가기는 모의이고 코어에 방어도가 없어 값은 「미측정」이다.
    /// </summary>
    public static class EnemyDefenseMetric
    {
        public const string Name = "턴당 적 방어도(T99)";

        /// <summary>정의: 적 한 턴에 적이 얻는 방어도의 합을 적 턴이 있었던 전투에서 평균한 값(레버리지 전).</summary>
        public const string Definition = "적 한 턴에 적이 얻는 방어도 합의 전투 평균(적 턴이 있었던 전투 기준, 레버리지 전)";

        public const double Weight = 0.0;
        public const string Unmeasured = "미측정";
        public const string WeightNote = "가중치 0 — 첫 측정 뒤 기획이 정함";
    }
}

namespace BalanceTuner.Eval
{
    public enum EnemyDefenseStatus
    {
        /// <summary>B를 못 재서(옛 카드 모델에는 방어도가 없음) 조건을 적용하지 않는다.</summary>
        Unmeasured,
        Pass,
        Violation
    }

    /// <summary>
    /// 기획 확정 T115: 모든 행에서 턴당 적 방어도 B ≤ 비율 × 턴당 기대 타격 합 E를 탈락 조건·지표로 둔다(R2의 T99 열과 연결).
    /// 비율(0.3)은 코드 상수가 아니라 입력 설정 파일(search_settings.json의 enemyDefenseCapRatio)에서 읽는다.
    /// 지금 평가기는 옛 카드 모델이라 B를 못 재므로 조건은 정의만 있고 평가 출력에는 「미측정」으로 표시한다(탈락 판정에 쓰지 않는다).
    /// </summary>
    public static class EnemyDefenseCondition
    {
        public const string Name = "적 방어도 한도(T115)";

        public static string Definition(double? ratio) =>
            $"모든 행 턴당 적 방어도 B ≤ {(ratio.HasValue ? ratio.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "(비율 미지정)")} × 턴당 E";

        /// <summary>B가 없으면(미측정) 조건을 적용하지 않는다. 비율이 없으면 미적용.</summary>
        public static EnemyDefenseStatus Check(double? defensePerTurn, double turnHit, double? ratio)
        {
            if (!defensePerTurn.HasValue || !ratio.HasValue)
                return EnemyDefenseStatus.Unmeasured;
            return defensePerTurn.Value <= ratio.Value * turnHit + 1e-9 ? EnemyDefenseStatus.Pass : EnemyDefenseStatus.Violation;
        }
    }
}
