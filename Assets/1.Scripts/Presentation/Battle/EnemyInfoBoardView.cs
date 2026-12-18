using System.Collections;
using System.Collections.Generic;
using System.Text;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 정보 간판(ART_BIBLE §6.4.1): 어두운 목재 간판에 이름 / 인력 숫자 / 행동까지 남은 카드 수 / 공격 정보.
    /// 숫자는 호출하는 쪽이 전투 상태(EnemyManpower, RemainingEnemyCount)와 적 정의에서 받아 넘긴다(인력은 T84 표시 규칙 적용).
    /// 적 덱 행(N40, EnemyDefinition.Deck)이면 공격 줄 대신 주사위별 면 두 줄과 다음 행동 예고 줄을 둔다(ART_BIBLE §6.4.2).
    /// 보스 단계 전환 규칙이 있는 적만 인력 보조 막대와 전환 눈금을 얹는다(§6.10).
    /// </summary>
    public sealed class EnemyInfoBoardView : MonoBehaviour
    {
        public const float Width = 3.2f;
        public const float Height = 2.1f;
        private const float TextWidth = Width * 0.93f;
        private const float CountPeakScale = 1.3f;
        private const float BarWidth = 2.0f;
        private const float BarHeight = 0.07f;
        private const float BarY = -Height * 0.115f; // 인력 숫자 아래, 카운트 줄 위
        private const float FlashDuration = 0.4f;
        // 적 덱 행(N40)은 줄이 많다(이름 / 인력 / 카운트 / 면 두 줄 / 다음 행동). 덱 행 간판은 Height 대신 DeckHeight로 키운다:
        // 위쪽 줄(이름·인력·방어도·인력 막대)은 간판 위 끝에서 잰 간격을 그대로 두고(그래서 DeckTopShift만큼 올림),
        // 아래쪽 네 줄은 간판 중심 기준 절대 값으로 0.2 간격으로 두어 맨 아래 「다음 행동」 줄 아래 여백이 0.36이 되게 한다(테두리에 안 겹친다).
        public const float DeckHeight = 2.6f;
        private const float DeckTopShift = (DeckHeight - Height) * 0.5f;
        private const float DeckCountY = -0.34f;
        private const float DeckFacesY1 = -0.54f;
        private const float DeckFacesY2 = -0.74f;
        private const float DeckNextY = -0.94f;
        private const float DeckFacesFontSize = 1.4f;
        private const float DeckNextFontSize = 1.45f;

        private TextMeshPro nameText;
        private BigNumberText manpowerText;
        private TextMeshPro overkillText;
        private TextMeshPro countText;
        private TextMeshPro attackText;
        private TextMeshPro[] diceFacesTexts;
        private TextMeshPro nextText;
        private bool isDeckEnemy;
        private float topShift; // 덱 행 간판이 커진 만큼 위쪽 줄을 올리는 양(덱 없는 적은 0)
        private BlockBadgeView block;

        /// <summary>적 방어도 방패(ART_BIBLE §6.13): 인력 숫자 오른쪽. 0이면 숨는다. 값은 코어 EnemyBlock 계열을 호출 쪽이 넘긴다.</summary>
        public BlockBadgeView Block => block;
        private Transform manpowerFill;
        private Vector3 manpowerFillInitialScale;
        private int shownAttackCount = -1;
        private bool attackChanged;

        public EnemyDefinition Definition { get; private set; }

        public static EnemyInfoBoardView Create(Transform parent, ArtSlotCatalog catalog, EnemyDefinition enemy,
            Vector3 worldPosition, float cameraPitchDegrees, float yawDegrees = 0f)
        {
            var go = new GameObject("EnemyInfoBoard");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            // 화면과 평행하게 세우고, N45 배치에서는 판넬 쪽(테이블 안쪽)으로 yawDegrees만큼 비스듬히 돌린다.
            go.transform.rotation = Quaternion.Euler(cameraPitchDegrees, yawDegrees, 0f);
            var view = go.AddComponent<EnemyInfoBoardView>();
            view.Build(catalog, enemy);
            return view;
        }

        private void Build(ArtSlotCatalog catalog, EnemyDefinition enemy)
        {
            Definition = enemy;
            isDeckEnemy = enemy.Deck != null;
            var boardHeight = isDeckEnemy ? DeckHeight : Height;
            topShift = isDeckEnemy ? DeckTopShift : 0f;

            var board = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyInfoBoard, catalog);
            board.transform.localScale = new Vector3(Width, boardHeight, 1f);
            PanelModels.AddTableStand(board);

            var name = EnemyText.Name(enemy);
            nameText = PrimitiveFactory.Text(transform, "Name", name, 2.2f, ArtPalette.Bone,
                new Vector3(0f, Height * 0.36f + topShift, -0.02f), true);
            FitLine(nameText, 2.2f);

            var manpower = PrimitiveFactory.Text(transform, "Manpower", "0", 7f, ArtPalette.Candle,
                new Vector3(0f, Height * 0.07f + topShift, -0.02f), true);
            manpowerText = manpower.gameObject.AddComponent<BigNumberText>();

            overkillText = PrimitiveFactory.Text(transform, "Overkill", UiText.Get("battle.overkill", "오버킬"),
                2.2f, ArtPalette.Candle, new Vector3(0.86f, Height * 0.07f + topShift, -0.02f), true);
            FitLine(overkillText, 2.2f, 1.05f);
            overkillText.gameObject.SetActive(false);
            block = BlockBadgeView.Create(transform, "EnemyBlock", new Vector3(Width * 0.5f - 0.3f, Height * 0.07f + topShift, -0.03f), 0.55f);

            isDeckEnemy = enemy.Deck != null;
            countText = PrimitiveFactory.Text(transform, "Count", string.Empty, 1.7f, ArtPalette.Bone,
                new Vector3(0f, isDeckEnemy ? DeckCountY : -Height * 0.22f, -0.02f), false);

            attackText = PrimitiveFactory.Text(transform, "Attack", string.Empty, 1.55f, ArtPalette.BoneDim,
                new Vector3(0f, -Height * 0.38f, -0.02f), false);
            if (isDeckEnemy) BuildDeckLines();

            // 전환 규칙이 없는 적은 막대·눈금을 만들지 않는다.
            if (enemy.BossPhase != null) BuildPhaseBar(enemy.BossPhase.HealthThresholdPercent);

            // 적 덱 행(N40-LIVE)은 옛 공격 필드(공격 주사위 수·면·행동까지 카드 수)가 휴면값이라 읽지 않는다: 공격 줄은 SetDeckFaces(코어
            // EnemyDiceFaces), 카운트 줄은 호출 쪽 ShowEnemyCount(코어 RemainingEnemyCount·NextEnemyRefill)가 바로 채운다.
            if (!isDeckEnemy)
            {
                SetAttack(enemy.AttackDiceCount);
                SetRemainingCount(enemy.CardsPerAction);
            }

            SetManpower(enemy.Manpower);
        }

        /// <summary>적 덱 행 전용 줄: 공격 줄을 끄고 주사위별 면 두 줄과 다음 행동 줄을 만든다.</summary>
        private void BuildDeckLines()
        {
            attackText.gameObject.SetActive(false);
            diceFacesTexts = new[]
            {
                PrimitiveFactory.Text(transform, "DiceFaces1", string.Empty, DeckFacesFontSize, ArtPalette.BoneDim,
                    new Vector3(0f, DeckFacesY1, -0.02f), false),
                PrimitiveFactory.Text(transform, "DiceFaces2", string.Empty, DeckFacesFontSize, ArtPalette.BoneDim,
                    new Vector3(0f, DeckFacesY2, -0.02f), false)
            };
            nextText = PrimitiveFactory.Text(transform, "Next", string.Empty, DeckNextFontSize, ArtPalette.Mustard,
                new Vector3(0f, DeckNextY, -0.02f), true);
            nextText.gameObject.SetActive(false);
        }

        /// <summary>
        /// 보스 단계 전환 보조 막대(§6.10). 값은 숫자가 보이고 막대는 보조다.
        /// 눈금은 코어 상수 HealthThresholdPercent 지점의 Mustard 짧은 세로 선이다.
        /// </summary>
        private void BuildPhaseBar(int thresholdPercent)
        {
            var bar = PrimitiveFactory.Empty(transform, "PhaseBar", new Vector3(0f, BarY + topShift, -0.02f)).transform;
            PrimitiveFactory.Quad(bar, "Track", new Vector2(BarWidth, BarHeight), MaterialLibrary.Unlit(ArtPalette.Void));
            manpowerFill = PrimitiveFactory.Quad(bar, "Fill", new Vector2(1f, BarHeight * 0.7f),
                MaterialLibrary.Unlit(ArtPalette.CandleDeep), new Vector3(0f, 0f, -0.002f)).transform;
            manpowerFillInitialScale = manpowerFill.localScale;
            var tickX = -BarWidth * 0.5f + BarWidth * Mathf.Clamp01(thresholdPercent / 100f);
            PrimitiveFactory.Quad(bar, "Threshold", new Vector2(0.035f, BarHeight * 2.4f),
                MaterialLibrary.Unlit(ArtPalette.Mustard), new Vector3(tickX, 0f, -0.004f));
        }

        /// <summary>적 인력(체력). T84에 따라 0 이하는 0으로 표시한다. 전환 규칙이 있으면 보조 막대도 갱신한다.</summary>
        public void SetManpower(BigInteger value)
        {
            if (value > 0) overkillText.gameObject.SetActive(false);
            manpowerText.Show(BigInteger.Max(BigInteger.Zero, value), Height * 10f * 0.33f, ArtPalette.Candle, maxWidth: TextWidth);
            if (manpowerFill == null) return;

            // 채움 = 현재 인력 / 정의 인력(왼쪽 고정). 0 이하는 비우고 시작값 이상은 가득 채운다.
            var max = Definition.Manpower;
            var fraction = value <= 0 || max <= 0 ? 0f : value >= max ? 1f : (float)((double)value / max);
            manpowerFill.gameObject.SetActive(fraction > 0f);
            var fillScale = manpowerFillInitialScale;
            fillScale.x = BarWidth * fraction;
            manpowerFill.localScale = fillScale;
            manpowerFill.localPosition = new Vector3(-BarWidth * 0.5f * (1f - fraction), 0f, -0.002f);
        }

        /// <summary>T84 오버킬 승리 때 인력 0 오른쪽에 표식만 보인다.</summary>
        public void ShowOverkill()
        {
            overkillText.gameObject.SetActive(true);
        }

        /// <summary>
        /// 행동까지 남은 카드 수(카드를 낼 때마다 줄어든다). nextRefill이 있으면(적 덱 행의 리필이 고정이 아닐 때 코어 NextEnemyRefill)
        /// 「행동까지 {0}장 · 다음 {1}」, 없으면 「행동까지 {0}장」.
        /// </summary>
        public void SetRemainingCount(int remaining, int? nextRefill = null)
        {
            var count = BigNumberFormat.ToText(remaining);
            countText.text = nextRefill.HasValue
                ? UiText.Format("battle.enemy.countNext", "행동까지 {0}장 · 다음 {1}", count, BigNumberFormat.ToText(nextRefill.Value))
                : UiText.Format("battle.enemy.count", "행동까지 {0}장", count);
            FitLine(countText, 1.7f, TextWidth / CountPeakScale);
        }

        /// <summary>
        /// 적 덱 행: 주사위 1~4번 각자의 면(코어 EnemyDiceFaces)을 두 줄(1·2번 / 3·4번)로 나눠 적는다.
        /// 공격 주사위 적에서는 쓰지 않는다(아무 일도 하지 않음).
        /// </summary>
        public void SetDeckFaces(IReadOnlyList<IReadOnlyList<int>> diceFaces)
        {
            if (!isDeckEnemy || diceFaces == null) return;
            for (var line = 0; line < diceFacesTexts.Length; line++)
            {
                var entries = new List<string>();
                for (var die = line * 2; die < diceFaces.Count && die < line * 2 + 2; die++)
                    entries.Add(UiText.Format("battle.enemy.dieFaces", "{0}번 {1}",
                        BigNumberFormat.ToText(die + 1), string.Join("/", diceFaces[die])));
                diceFacesTexts[line].text = string.Join(" · ", entries);
                FitLine(diceFacesTexts[line], DeckFacesFontSize);
            }
        }

        /// <summary>
        /// 적 덱 행: 다음 행동 예고 줄 「다음 행동: {0}장 · {1}」(ART_BIBLE §6.4.2). 카드 이름은 호출 쪽이 코어 예고(EnemyForecast) 순서대로 넘기고,
        /// 장수는 그 목록 길이다. 길면 글자를 줄이고 줄바꿈하지 않는다. 비어 있으면 줄을 숨긴다. 공격 주사위 적에서는 쓰지 않는다.
        /// </summary>
        public void SetForecast(IReadOnlyList<string> cardNames)
        {
            if (!isDeckEnemy) return;
            var hasForecast = cardNames != null && cardNames.Count > 0;
            nextText.gameObject.SetActive(hasForecast);
            if (!hasForecast) return;
            nextText.text = UiText.Format("battle.enemy.next", "다음 행동: {0}장 · {1}",
                BigNumberFormat.ToText(cardNames.Count), string.Join(", ", cardNames));
            FitLine(nextText, DeckNextFontSize);
        }

        /// <summary>카운트가 줄 때 숫자가 짧게 튄다(§6.4).</summary>
        public IEnumerator PunchCount()
        {
            yield return Tween.Run(0.2f, Ease.OutCubic, t =>
                countText.transform.localScale = Vector3.one * (1f + (CountPeakScale - 1f) * Mathf.Sin(t * Mathf.PI)));
            countText.transform.localScale = Vector3.one;
        }

        /// <summary>공격 줄: 주사위 개수와 면(규칙 값 그대로).</summary>
        public void SetAttack(int attackDiceCount)
        {
            if (isDeckEnemy) return; // 적 덱 행은 공격 줄 대신 SetDeckFaces 두 줄을 쓴다
            attackChanged = shownAttackCount >= 0 && shownAttackCount != attackDiceCount;
            shownAttackCount = attackDiceCount;

            var faces = new StringBuilder();
            for (var i = 0; i < Definition.AttackFaces.Count; i++)
            {
                if (i > 0) faces.Append('/');
                faces.Append(Definition.AttackFaces[i]);
            }

            attackText.text = UiText.Format("battle.enemy.attack", "공격 주사위 {0}개 · 눈 {1}",
                BigNumberFormat.ToText(attackDiceCount), faces.ToString());
            FitLine(attackText, 1.55f);
        }

        /// <summary>
        /// 단계 전환(§6.10 ④): 카운트 숫자와, 직전 SetAttack으로 값이 바뀐 경우의 공격 줄이 Candle로 두 번 번쩍인다(0.4초).
        /// 값 갱신은 호출 쪽이 SetAttack·SetRemainingCount로 먼저 한다.
        /// </summary>
        public IEnumerator FlashPhaseValues()
        {
            var flashAttack = attackChanged;
            attackChanged = false;
            Color countBase = ArtPalette.Bone;
            Color attackBase = ArtPalette.BoneDim;
            Color candle = ArtPalette.Candle;
            yield return Tween.Run(FlashDuration, Ease.Linear, t =>
            {
                var blink = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f));
                countText.color = Color.Lerp(countBase, candle, blink);
                countText.transform.localScale = Vector3.one * (1f + (CountPeakScale - 1f) * Mathf.Sin(t * Mathf.PI));
                if (flashAttack) attackText.color = Color.Lerp(attackBase, candle, blink);
            });
            countText.color = countBase;
            countText.transform.localScale = Vector3.one;
            attackText.color = attackBase;
        }

        private static void FitLine(TextMeshPro label, float fontSize, float maxWidth = TextWidth)
        {
            label.fontSize = fontSize;
            var width = label.GetPreferredValues(label.text).x;
            if (width > maxWidth) label.fontSize *= maxWidth / width;
        }
    }
}
