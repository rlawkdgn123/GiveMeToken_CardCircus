using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// P5 전투 연결(A-8): RunProgression 명령(PlayCard/Pass)만 부르고, 돌아온 BattleActionResult와 BattleState 값을 순서대로 연출한다.
    /// 화면은 규칙을 계산하지 않는다(체력·인력·피해·보상 숫자는 모두 코어 값 그대로). 전투가 끝나면 onFinished를 부르며,
    /// RunProgression.CompleteBattle() 호출과 다음 화면 전환은 호출하는 쪽(App 흐름)이 맡는다.
    /// 연출 순서(ART_BIBLE §6.3): 비용 지불 → 주사위 1~4 굴림(최솟값 재굴림) → 피해 → 버림·드로우 → 적 카운트 → (0이면) 적 공격.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private RunProgression run;
        private Action<BattleStatus> onFinished;
        private bool sequenceBusy;
        private int pendingFatalIndex = -1;
        private HealthMeterView healthMeter;
        private PassBellView passBell;
        private Transform submitAnchor;
        private TextMeshPro banner;
        private bool bannerIsHoverWarning;
        private Transform bannerRoot;
        private Transform bannerBoard;
        private TextMeshPro attackResultText;
        private Transform attackResultBoard;
        private float attackResultRightX;

        public RunProgression Run => run;
        public bool IsSequenceBusy => sequenceBusy;
        public HealthMeterView HealthMeter => healthMeter;
        public PassBellView PassBell => passBell;

        /// <summary>테이블 위 체력 간판·패스 벨·제출 자리·안내 간판(P5). Awake에서 한 번 만든다.</summary>
        private void BuildRunObjects()
        {
            healthMeter = HealthMeterView.Create(transform, catalog,
                BattleLayout.OnTable(BattleLayout.HealthMeterSpot, 0.75f), CameraPose.BattlePitch);
            passBell = PassBellView.Create(transform, cam, catalog,
                BattleLayout.OnTable(BattleLayout.PassObjectSpot), CameraPose.BattlePitch);
            passBell.Clicked += OnPassClicked;
            hand.CardClicked += OnCardClicked;

            var submit = BattleLayout.SubmitZone.Center;
            // 낸 카드는 제출 자리 천 위에 앞면을 위로 눕힌다(X 90°, 카드 앞면 -Z가 위를 본다).
            submitAnchor = PrimitiveFactory.Empty(transform, "SubmitAnchor", new Vector3(submit.x, 0.06f, submit.y)).transform;
            submitAnchor.rotation = Quaternion.Euler(90f, 0f, 0f);

            // 안내 배너(UI 패널 3D 규칙): 두께 있는 간판 + 앞면 글자. 간판 폭은 문구 길이에 맞춘다(ShowBanner).
            bannerRoot = PrimitiveFactory.Empty(transform, "Banner").transform;
            bannerRoot.position = new Vector3(0f, 2.2f, -1.4f);
            bannerRoot.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            bannerBoard = PanelModels.Create(bannerRoot, "BannerBoard", new Vector2(6f, 0.75f), new Vector3(0f, 0f, 0.01f),
                ArtPalette.Soot, 0.1f).transform;
            banner = PrimitiveFactory.Text(bannerRoot, "BannerText", string.Empty, 4f, ArtPalette.Bone, Vector3.zero, true);
            bannerRoot.gameObject.SetActive(false);

            // 적 공격 결과 줄(T67): 상대 주사위 줄 왼쪽 빈 테이블 위 3D 명판에 「눈 합 → 피해」(주사위를 가리지 않게).
            // 다음 행동을 시작하면 숨긴다. 명판은 글자의 자식이라 글자와 함께 켜지고 꺼진다.
            // 명판 오른쪽 끝을 상대 주사위 구역 왼쪽 경계 0.15 앞에 고정하고, 폭은 문구에 맞춰 왼쪽으로 늘린다(ShowAttackResult).
            var opponentZone = BattleLayout.OpponentDiceZone;
            attackResultRightX = opponentZone.Center.x - opponentZone.Size.x * 0.5f - 0.15f;
            attackResultText = PrimitiveFactory.Text(transform, "EnemyAttackResult", string.Empty, 2.2f, ArtPalette.Blood,
                Vector3.zero, true);
            attackResultText.transform.position = new Vector3(attackResultRightX - 2.1f, 0.75f, opponentZone.Center.y - 0.3f);
            attackResultText.transform.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            attackResultBoard = PanelModels.Create(attackResultText.transform, "EnemyAttackResultBoard", new Vector2(4.2f, 0.5f),
                new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.08f).transform;
            attackResultText.gameObject.SetActive(false);

            if (showSampleHand)
            {
                healthMeter.Show(12);
                passBell.SetInteractable(true);
            }
        }

        /// <summary>실제 런에 연결해 전투를 보인다. RunProgression이 Battle 단계여야 한다. 샘플 표시와 샘플 키 입력은 꺼진다.</summary>
        public void Initialize(RunProgression progression, Action<BattleStatus> finished = null)
        {
            run = progression ?? throw new ArgumentNullException(nameof(progression));
            if (run.Phase != RunPhase.Battle || run.Battle == null)
                throw new InvalidOperationException("RunProgression must be in the Battle phase.");

            onFinished = finished;
            showSampleHand = false;
            if (sampleRoll != null) StopCoroutine(sampleRoll);
            sampleRoll = null;
            sequenceBusy = false;

            var battle = run.Battle;
            ShowEnemy(battle.Enemy);

            for (var i = 0; i < playerDice.Count && i < run.Dice.Count; i++) playerDice.SetFaces(i, run.Dice[i].Faces);
            playerDice.ShowUnknown();

            var enemyFaces = battle.Enemy.AttackFaces.Select(face => (BigInteger)face).ToList();
            for (var i = 0; i < opponentDice.Count; i++) opponentDice.SetFaces(i, enemyFaces);
            opponentDice.ShowUnknown();

            RefreshFromState();
        }

        /// <summary>BattleState 값으로 손패·더미·체력·적 정보를 다시 그린다(연출 사이의 기준 상태).</summary>
        private void RefreshFromState()
        {
            var battle = run.Battle;
            hand.SetCards(battle.Hand.Select(card => new HandEntry(card.Definition, card)).ToList(), run.BaseCardFaceBonus);
            MarkSupported(battle);
            var ongoing = battle.Status == BattleStatus.Ongoing;
            if (ongoing)
            {
                for (var i = 0; i < battle.Hand.Count; i++) hand.SetFatalWarning(i, battle.PreviewCard(i).WouldBeFatal);
            }

            drawPile.SetCount(battle.DrawCount);
            discardPile.SetCount(battle.DiscardPile.Count);
            healthMeter.Show(battle.PlayerHealth);
            healthMeter.HidePreview();
            enemyInfo.SetManpower(battle.EnemyManpower);
            enemyInfo.SetRemainingCount(battle.RemainingEnemyCount);
            ShowOpponentDiceCount(battle.CurrentAttackDiceCount);
            playerDice.ShowRerollStack(battle.RemainingRerollStacks);
            passBell.SetInteractable(ongoing && !sequenceBusy);
            pendingFatalIndex = -1;
        }

        /// <summary>효과가 구현되지 않은 카드(PreviewCard.HasSupportedEffect = false)는 감광한다. 낼 수 없는 카드라 사망 경고와 달리 어둡게 한다.</summary>
        private void MarkSupported(BattleState battle)
        {
            if (battle.Status != BattleStatus.Ongoing) return;
            for (var i = 0; i < battle.Hand.Count && i < hand.Count; i++)
                hand.ViewAt(i).SetSupported(battle.PreviewCard(i).HasSupportedEffect);
        }

        /// <summary>상대 주사위 자리는 현재 공격 주사위 수(코어 값, 보스 단계 전환 반영)만큼만 보인다.</summary>
        private void ShowOpponentDiceCount(int count)
        {
            opponentDice.SetOpponentCount(count); // 활성 개수와 홈 정렬은 DiceRowView가 맡는다
            if (enemyInfo != null) enemyInfo.SetAttack(count);
        }

        /// <summary>사망 경고 대기(같은 카드 재클릭 확인, T65)를 우클릭 또는 Esc로 취소한다.</summary>
        private void UpdatePendingCancel()
        {
            if (pendingFatalIndex < 0) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var cancel = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                         (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
            if (!cancel) return;
            pendingFatalIndex = -1;
            hand.ClearSelection();
            HideBanner();
        }

        /// <summary>손패에 마우스를 올리면 체력 간판에 「현재 → 결제 후」(코어 미리보기 값)를 띄운다(§6.11).</summary>
        private void UpdateRunHover()
        {
            if (run == null || healthMeter == null) return;
            UpdatePendingCancel();
            var battle = run.Battle;
            var index = hand.HoveredIndex;
            if (sequenceBusy || battle == null || battle.Status != BattleStatus.Ongoing || index < 0 || index >= battle.Hand.Count)
            {
                healthMeter.HidePreview();
                if (bannerIsHoverWarning && pendingFatalIndex < 0) HideBanner();
                return;
            }

            var preview = battle.PreviewCard(index);
            healthMeter.ShowPreview(battle.PlayerHealth, preview.HealthAfterPayment, preview.WouldBeFatal);

            // 사망 경고 호버 문구(§6.11). 재클릭 확인 대기 중이면 그 문구를 그대로 둔다.
            if (pendingFatalIndex < 0)
            {
                if (preview.WouldBeFatal)
                    ShowBanner(UiText.Get("battle.warning.fatal", "체력이 0 이하가 되어 사망합니다"), ArtPalette.Blood, true);
                else if (bannerIsHoverWarning)
                    HideBanner();
            }
        }

        private void OnCardClicked(int index)
        {
            if (run == null || sequenceBusy || run.Battle.Status != BattleStatus.Ongoing) return;
            if (index < 0 || index >= run.Battle.Hand.Count) return;

            var preview = run.Battle.PreviewCard(index);
            if (!preview.HasSupportedEffect)
            {
                ShowBanner(UiText.Get("battle.card.unsupported", "아직 효과가 구현되지 않은 카드입니다"), ArtPalette.BoneDim);
                hand.ClearSelection();
                return;
            }

            // 사망 경고(§6.11): 금지가 아니라 확인. 임시로 같은 카드를 한 번 더 누르면 확인으로 본다(확인 간판 Ui.Warning.Confirm은 P9).
            if (preview.WouldBeFatal && pendingFatalIndex != index)
            {
                pendingFatalIndex = index;
                ShowBanner(UiText.Get("battle.warning.confirmAgain", "사망합니다. 같은 카드를 한 번 더 누르면 계속합니다"), ArtPalette.Blood);
                return;
            }

            pendingFatalIndex = -1;
            StartCoroutine(PlayCardSequence(index, preview.HealthAfterPayment));
        }

        private void OnPassClicked()
        {
            if (run == null || sequenceBusy || run.Battle.Status != BattleStatus.Ongoing) return;
            StartCoroutine(PassSequence());
        }

        private IEnumerator PlayCardSequence(int handIndex, BigInteger healthAfterPayment)
        {
            sequenceBusy = true;
            HideBanner();
            attackResultText.gameObject.SetActive(false);
            hand.ClearSelection();
            healthMeter.HidePreview();
            passBell.SetInteractable(false);

            var played = hand.Detach(handIndex, submitAnchor);
            var result = run.PlayCard(handIndex);
            var battle = run.Battle;

            // 1) 비용 지불: 낸 카드가 제출 자리로 가고 체력이 결제 후 값으로 바뀐다.
            if (played != null) played.SetTarget(Vector3.zero, 0f, 0.85f);
            healthMeter.Show(healthAfterPayment);
            FloatingText.Spawn(this, transform, "-" + BigNumberFormat.ToText(result.PaidCost), ArtPalette.Blood,
                healthMeter.FloatAnchor, CameraPose.BattlePitch);
            yield return new WaitForSecondsRealtime(0.35f);

            // 결제로 사망: 카드는 처리되지 않는다(기획서 §5).
            if (result.Status == BattleStatus.Dead && result.PlayerRolls.Count == 0)
            {
                if (played != null) Destroy(played.gameObject);
                yield return FinishSequence(result.Status);
                yield break;
            }

            // 2) 주사위 1~4 굴림 + 최솟값 재굴림 + 카드 효과로 바뀐 값
            yield return playerDice.PlayCardRolls(result.PlayerRolls, result.AdjustedPlayerRolls, result.Rerolls,
                (stacksBefore, stacksAfter) => playerDice.ShowRerollStack(stacksAfter)); // 재굴림마다 코어가 준 남은 스택(DieReroll.StacksAfter)

            // 3) 피해
            if (result.CardDamage.Sign != 0 && enemyStandee != null)
            {
                StartCoroutine(enemyStandee.PlayHit());
                FloatingText.Spawn(this, transform, "-" + BigNumberFormat.ToText(result.CardDamage), ArtPalette.Candle,
                    enemyStandee.transform.position + new Vector3(0f, enemyStandee.Height * 0.6f, -0.6f), CameraPose.BattlePitch, 6f);
            }

            enemyInfo.SetManpower(battle.EnemyManpower);
            yield return new WaitForSecondsRealtime(0.45f);

            // 4) 버림·드로우
            if (played != null) Destroy(played.gameObject);
            hand.SetCards(battle.Hand.Select(card => new HandEntry(card.Definition, card)).ToList(), run.BaseCardFaceBonus);
            MarkSupported(battle);
            drawPile.SetCount(battle.DrawCount);
            discardPile.SetCount(battle.DiscardPile.Count);

            // 보스 단계 전환(임시: 안내 간판 한 줄. 눈금·표식 연출은 P9)
            if (result.PhaseTransition != null)
            {
                ShowBanner(UiText.Get("battle.boss.phase", "보스가 본모습을 드러냅니다"), ArtPalette.Blood);
                ShowOpponentDiceCount(result.PhaseTransition.CurrentAttackDiceCount);
                yield return new WaitForSecondsRealtime(0.9f);
                HideBanner();
            }

            if (result.Status == BattleStatus.Won)
            {
                if (enemyStandee != null) yield return enemyStandee.PlayKnockOut();
                if (result.DidOverkill)
                {
                    ShowBanner(UiText.Get("battle.overkill", "오버킬"), ArtPalette.Candle);
                    yield return new WaitForSecondsRealtime(0.6f);
                }

                FloatingText.Spawn(this, transform, BigNumberFormat.Signed(result.VictoryReward), ArtPalette.Candle,
                    healthMeter.FloatAnchor, CameraPose.BattlePitch);
                healthMeter.Show(battle.PlayerHealth);
                yield return FinishSequence(result.Status);
                yield break;
            }

            // 5) 적 카운트
            if (result.EnemyAttacked)
            {
                enemyInfo.SetRemainingCount(0);
                yield return enemyInfo.PunchCount();
                yield return EnemyAttackSequence(result.EnemyAttackRolls, result.EnemyDamage);
            }
            else
            {
                enemyInfo.SetRemainingCount(battle.RemainingEnemyCount);
                yield return enemyInfo.PunchCount();
            }

            if (battle.Status != BattleStatus.Ongoing)
            {
                yield return FinishSequence(battle.Status);
                yield break;
            }

            sequenceBusy = false;
            RefreshFromState();
        }

        private IEnumerator PassSequence()
        {
            sequenceBusy = true;
            HideBanner();
            attackResultText.gameObject.SetActive(false);
            hand.ClearSelection();
            healthMeter.HidePreview();
            passBell.SetInteractable(false);

            var result = run.Pass();
            yield return passBell.PlayRing();
            yield return EnemyAttackSequence(result.EnemyAttackRolls, result.EnemyDamage);

            if (run.Battle.Status != BattleStatus.Ongoing)
            {
                yield return FinishSequence(run.Battle.Status);
                yield break;
            }

            sequenceBusy = false;
            RefreshFromState();
        }

        /// <summary>
        /// 적 공격(T67 후속): 상대 주사위가 코어가 실제로 굴린 눈(EnemyAttackRolls, 굴린 순서)으로 굴러 멈춘 뒤
        /// 스탠디가 앞으로 튀고, 최종 피해(EnemyDamage = 눈의 합 × 레버리지, 올림 — 코어 계산)만큼 체력이 줄어든다.
        /// 화면은 합이나 배율을 따로 계산하지 않는다. 눈은 다음 공격까지 그대로 남는다.
        /// </summary>
        private IEnumerator EnemyAttackSequence(IReadOnlyList<BigInteger> rolls, BigInteger damage)
        {
            if (rolls != null && rolls.Count > 0)
            {
                yield return opponentDice.PlayPlainRolls(rolls);
                ShowAttackResult(rolls, damage, run.Battle.LeverageTenths);
            }
            if (enemyStandee != null) yield return enemyStandee.PlayAttack();
            FloatingText.Spawn(this, transform, "-" + BigNumberFormat.ToText(damage), ArtPalette.Blood,
                healthMeter.FloatAnchor, CameraPose.BattlePitch);
            healthMeter.Show(run.Battle.PlayerHealth);
            yield return Tween.Shake(healthMeter.transform, 0.08f, 0.25f);
            enemyInfo.SetRemainingCount(run.Battle.RemainingEnemyCount);
        }

        /// <summary>
        /// 「눈 합 N → 피해 D」. N은 화면에 굴린 눈을 더한 값(레버리지 적용 전, 코어 정의와 같음),
        /// D는 코어 최종 피해 EnemyDamage(합 × 레버리지, 올림). 레버리지가 1이 아니면 배율과 「올림」을 함께 적어
        /// 두 숫자가 왜 다른지 보이게 한다. 배율 곱셈·올림은 화면이 하지 않는다.
        /// </summary>
        private void ShowAttackResult(IReadOnlyList<BigInteger> rolls, BigInteger damage, int leverageTenths)
        {
            var sum = BigInteger.Zero;
            foreach (var roll in rolls) sum += roll;

            attackResultText.text = leverageTenths == 10
                ? UiText.Format("battle.enemy.attackResult", "눈 합 {0} → 피해 {1}",
                    BigNumberFormat.ToText(sum), BigNumberFormat.ToText(damage))
                : UiText.Format("battle.enemy.attackResultLeverage", "눈 합 {0} × {1} (올림) → 피해 {2}",
                    BigNumberFormat.ToText(sum), BigNumberFormat.Factor(leverageTenths, 10), BigNumberFormat.ToText(damage));
            attackResultText.gameObject.SetActive(true);
            // 명판 폭 = 문구 폭 + 여백, 오른쪽 끝은 고정(상대 주사위 구역을 침범하지 않음).
            attackResultText.ForceMeshUpdate();
            var width = Mathf.Max(2.4f, attackResultText.preferredWidth + 0.5f);
            attackResultBoard.localScale = new Vector3(width, attackResultBoard.localScale.y, attackResultBoard.localScale.z);
            var position = attackResultText.transform.position;
            attackResultText.transform.position = new Vector3(attackResultRightX - width * 0.5f, position.y, position.z);
        }

        private IEnumerator FinishSequence(BattleStatus status)
        {
            passBell.SetInteractable(false);
            healthMeter.Show(run.Battle.PlayerHealth);
            if (status == BattleStatus.Won)
                ShowBanner(UiText.Get("battle.result.won", "승리"), ArtPalette.Candle);
            else if (status == BattleStatus.Dead)
            {
                ShowBanner(UiText.Get("battle.result.dead", "사망"), ArtPalette.Blood);
                yield return ShowDeathVignette();
            }

            yield return new WaitForSecondsRealtime(1.2f);
            onFinished?.Invoke(status);
        }

        /// <summary>사망 연출(§6.11): 화면 비네트 위에 Blood 비네트를 겹쳐 짙게 한다.</summary>
        private IEnumerator ShowDeathVignette()
        {
            if (vignette == null) yield break;
            var texture = ProceduralTextures.Vignette(new Color32(ArtPalette.Blood.r, ArtPalette.Blood.g, ArtPalette.Blood.b, 200), 128, 0.5f);
            var quad = PrimitiveFactory.Quad(vignette, "DeathVignette", Vector2.one,
                MaterialLibrary.Unlit(new Color32(255, 255, 255, 255), texture, true), new Vector3(0f, 0f, -0.001f));
            quad.transform.localScale = Vector3.one * 0.2f;
            yield return Tween.Scale(quad.transform, Vector3.one, 0.5f, Ease.OutCubic);
        }

        private void ShowBanner(string text, Color color, bool hoverWarning = false)
        {
            if (banner == null) return;
            bannerIsHoverWarning = hoverWarning;
            banner.text = text;
            banner.color = color;
            bannerRoot.gameObject.SetActive(true);
            // 간판 폭 = 문구 폭 + 좌우 여백(PanelModels 루트 localScale이 크기·두께).
            banner.ForceMeshUpdate();
            var width = Mathf.Max(2f, banner.preferredWidth + 0.8f);
            bannerBoard.localScale = new Vector3(width, bannerBoard.localScale.y, bannerBoard.localScale.z);
        }

        private void HideBanner()
        {
            if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);
        }
    }
}
