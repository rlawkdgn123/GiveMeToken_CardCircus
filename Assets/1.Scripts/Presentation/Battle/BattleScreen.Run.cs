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
    /// 연출 순서(ART_BIBLE §6.3, T105-D): 비용 지불 → 남은 손패 버림 → [섞기] → 한 장씩 뽑기(코어 PileMoves 순서) → 주사위 1~k 굴림 → 효과 → 낸 카드 버림 → 적 카운트 → (0이면) 적 공격.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private RunProgression run;
        private Action<BattleStatus> onFinished;
        private bool sequenceBusy;
        private CardListPanel pileList;
        private bool pileClicksHooked;
        private int pileListClosedFrame = -1;
        private EventGoalBoardView eventGoals;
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
        private bool fastForward; // 빠르게 넘기기(스페이스 누름 중)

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
            // 이벤트 목표 간판(§6.8): 테이블 왼쪽 뒤 모서리 위(화면 왼쪽 위 빈 자리, 720p 약 x 210~450·y 80~200 계산값).
            eventGoals = EventGoalBoardView.Create(transform, new Vector3(-4.6f, 1.54f, 3.06f + BattleLayout.TableShiftZ), CameraPose.BattlePitch);
            hand.CardClicked += OnCardClicked;

            var submit = BattleLayout.SubmitZone.Center;
            // 낸 카드는 제출 자리 천 위에 앞면을 위로 눕힌다(X 90°, 카드 앞면 -Z가 위를 본다).
            submitAnchor = PrimitiveFactory.Empty(transform, "SubmitAnchor", new Vector3(submit.x, 0.06f, submit.y)).transform;
            submitAnchor.rotation = Quaternion.Euler(90f, 0f, 0f);

            // 안내 배너(UI 패널 3D 규칙): 두께 있는 간판 + 앞면 글자. 간판 폭은 문구 길이에 맞춘다(ShowBanner).
            // 자리: 화면 맨 위 빈 띠(스탠디 이름표·적 정보 간판 사이 위). 주사위 줄·체력 간판·체력 미리보기를 가리지 않는다
            // (Codex 정적 투영 후보 A, pitch 40·FOV 35, 720p y≈7~47).
            bannerRoot = PrimitiveFactory.Empty(transform, "Banner").transform;
            bannerRoot.position = new Vector3(0f, 4.44f, 0.48f);
            bannerRoot.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            bannerBoard = PanelModels.Create(bannerRoot, "BannerBoard", new Vector2(6f, 0.46f), new Vector3(0f, 0f, 0.01f),
                ArtPalette.Soot, 0.1f).transform;
            banner = PrimitiveFactory.Text(bannerRoot, "BannerText", string.Empty, 2.45f, ArtPalette.Bone, Vector3.zero, true);
            bannerRoot.gameObject.SetActive(false);

            // 적 공격 결과 줄(T67): 상대 주사위 줄 왼쪽 빈 테이블 위 3D 명판에 「타격 합 → 피해」(주사위를 가리지 않게).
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
            drawPile.gameObject.SetActive(true);
            discardPile.gameObject.SetActive(true);
            passBell.gameObject.SetActive(true);
            HookPileClicks();

            var battle = run.Battle;
            ShowEnemy(battle.Enemy);

            for (var i = 0; i < playerDice.Count && i < run.Dice.Count; i++) playerDice.SetFaces(i, run.Dice[i].Faces);
            playerDice.ShowReady();

            // 적 덱 행(N40-LIVE)이면 주사위마다 자기 면(코어 EnemyDiceFaces)만 읽고, 옛 공격 필드(AttackFaces)는 읽지 않는다(휴면값).
            // 공격 주사위 적(EnemyDiceFaces == null)만 전부 같은 공격 면을 쓴다.
            var deckFaces = battle.EnemyDiceFaces;
            var enemyFaces = deckFaces == null
                ? battle.Enemy.AttackFaces.Select(face => (BigInteger)face).ToList()
                : null;
            for (var i = 0; i < opponentDice.Count; i++)
            {
                if (deckFaces == null) opponentDice.SetFaces(i, enemyFaces);
                else if (i < deckFaces.Count) opponentDice.SetFaces(i, deckFaces[i].Select(face => (BigInteger)face).ToList());
            }

            if (deckFaces != null) enemyInfo.SetDeckFaces(deckFaces);
            opponentDice.ShowReady();

            RefreshFromState();
        }

        /// <summary>BattleState 값으로 손패·더미·체력·적 정보를 다시 그린다(연출 사이의 기준 상태).</summary>
        private void RefreshFromState()
        {
            var battle = run.Battle;
            hand.SetCards(battle.Hand.Select(card => new HandEntry(card.Definition, card)).ToList(), run.BaseCardFaceBonus);
            MarkSupported(battle);
            var ongoing = battle.Status == BattleStatus.Ongoing;

            drawPile.SetCount(battle.DrawCount);
            discardPile.SetCount(battle.DiscardPile.Count);
            healthMeter.Show(battle.PlayerHealth);
            healthMeter.HidePreview();
            healthMeter.Block.Show(battle.PlayerBlock);
            enemyInfo.Block.Show(battle.EnemyBlock);
            eventGoals.Show(run.CurrentEventBattleGoals); // 이벤트 전투가 아니면 null → 숨김
            enemyInfo.SetManpower(battle.EnemyManpower);
            ShowEnemyCount(battle.RemainingEnemyCount);
            ShowEnemyForecast();
            // 덱 행은 상대 주사위 4자리 고정(DiceCount)이고 옛 공격 주사위 수(CurrentAttackDiceCount)는 읽지 않는다.
            ShowOpponentDiceCount(battle.EnemyDiceFaces != null ? EnemyDeckDefinition.DiceCount : battle.CurrentAttackDiceCount);
            playerDice.ShowRerollStack(battle.RemainingRerollStacks);
            passBell.SetInteractable(ongoing && !sequenceBusy && battle.PendingPreservation == 0);
            if (ongoing && battle.PendingPreservation > 0)
                ShowBanner($"보존 {battle.PendingPreservation}을 받을 카드를 누르세요", ArtPalette.Candle);
        }

        /// <summary>효과가 구현되지 않은 카드(PreviewCard.HasSupportedEffect = false)는 감광한다. 낼 수 없는 카드라 사망 경고와 달리 어둡게 한다.</summary>
        private void MarkSupported(BattleState battle)
        {
            if (battle.Status != BattleStatus.Ongoing) return;
            for (var i = 0; i < battle.Hand.Count && i < hand.Count; i++)
            {
                var preview = battle.PreviewCard(i);
                hand.ViewAt(i).SetSupported(preview.HasSupportedEffect && preview.CanAfford);
                hand.ViewAt(i).ShowPayableCost(preview.Cost);
                hand.SetFatalWarning(i, preview.CanAfford && preview.WouldBeFatal);
            }
        }

        /// <summary>상대 주사위 자리는 현재 공격 주사위 수(코어 값, 보스 단계 전환 반영)만큼만 보인다.</summary>
        private void ShowOpponentDiceCount(int count)
        {
            // 적 덱 행(N40)은 상대 주사위 4자리를 모두 쓴다(보스 단계 전환도 주사위 수를 바꾸지 않음).
            if (run.Battle.EnemyDiceFaces != null) count = EnemyDeckDefinition.DiceCount;
            opponentDice.SetOpponentCount(count); // 활성 개수와 홈 정렬은 DiceRowView가 맡는다
            if (enemyInfo != null) enemyInfo.SetAttack(count); // 적 덱 행에서는 간판이 무시한다(면은 SetDeckFaces 두 줄)
        }

        /// <summary>
        /// 적 카운트 줄. 적 덱 행에서 리필이 고정이 아니면 「다음 {1}」(코어 NextEnemyRefill)을 붙인다.
        /// turn이 있으면(이번 행동에 적 턴이 있었음) 그 턴이 채운 값(코어 RefilledCount = 턴 직전의 NextEnemyRefill)을 쓴다.
        /// </summary>
        private void ShowEnemyCount(int remaining, EnemyTurnResult turn = null)
        {
            var battle = run.Battle;
            int? next = null;
            if (battle.EnemyDeck != null && !battle.EnemyDeck.IsRefillFixed)
                next = turn != null ? turn.RefilledCount : battle.NextEnemyRefill;
            enemyInfo.SetRemainingCount(remaining, next);
        }

        /// <summary>적 덱 행의 다음 행동 예고 줄(코어 EnemyForecast, 카드 이름은 카드 문구 공급자). 공격 주사위 적이면 간판이 무시한다.</summary>
        private void ShowEnemyForecast()
        {
            var battle = run.Battle;
            enemyInfo.SetForecast(battle.EnemyForecast.Select(DefaultCardTextSource.GetName).ToList());

            // N45: 예고 카드 칸과 적 덱·버린 더미를 코어 값으로 맞춘다. 연출 사이의 기준 상태와 적 행동 연출 **끝**에서만 부른다
            // (행동 연출 중에는 EnemyForecast가 이미 새 예고이므로 읽지 않고 결과 스냅샷 EnemyTurn.Plays·NextForecast를 쓴다).
            if (forecastRow != null && battle.EnemyDeck != null)
                forecastRow.Show(battle.EnemyForecast, battle.EnemyDeck.DrawCount, battle.EnemyDeck.DiscardCount);
        }

        /// <summary>손패에 마우스를 올리면 체력 간판에 「현재 → 결제 후」(코어 미리보기 값)를 띄운다(§6.11).</summary>
        private void UpdateRunHover()
        {
            if (run == null || healthMeter == null) return;
            UpdateFastForward();
            if (IsDragBusy || ChoosingPreservation) return; // 끄는 중·확인 간판: 체력 미리보기는 끌기 시작 때 띄운 값을 그대로 둔다(BattleScreen.Drag.cs)
            var battle = run.Battle;
            var index = hand.HoveredIndex;
            if (sequenceBusy || PileListOpen || battle == null || battle.Status != BattleStatus.Ongoing || index < 0 || index >= battle.Hand.Count)
            {
                healthMeter.HidePreview();
                if (bannerIsHoverWarning) HideBanner();
                return;
            }

            var preview = battle.PreviewCard(index);
            if (!preview.CanAfford)
            {
                healthMeter.HidePreview();
                ShowBanner("칩이 부족합니다", ArtPalette.Blood, true);
                return;
            }
            healthMeter.ShowPreview(battle.PlayerHealth, preview.HealthAfterPayment, preview.WouldBeFatal);

            // 사망 경고 호버 문구(§6.11).
            if (preview.WouldBeFatal)
                ShowBanner(UiText.Get("battle.warning.fatal", "체력이 0 이하가 되어 사망합니다"), ArtPalette.Blood, true);
            else if (bannerIsHoverWarning)
                HideBanner();
        }

        /// <summary>카드를 눌렀다 뗐을 때(N45): 선택만 바뀌고 내지 않는다. 내기는 끌어 제출선 위에 놓는 것뿐이다(BattleScreen.Drag.cs).</summary>
        private void OnCardClicked(int index)
        {
            if (run == null || sequenceBusy || PileListOpen || IsDragBusy || run.Battle.Status != BattleStatus.Ongoing) return;
            if (index < 0 || index >= run.Battle.Hand.Count) return;
            if (ChoosingPreservation)
            {
                SelectPreservation(index);
                return;
            }

            if (!run.Battle.PreviewCard(index).HasSupportedEffect)
            {
                ShowBanner(UiText.Get("battle.card.unsupported", "아직 효과가 구현되지 않은 카드입니다"), ArtPalette.BoneDim);
                hand.ClearSelection();
            }
        }

        private void OnPassClicked()
        {
            if (run == null || sequenceBusy || PileListOpen || IsDragBusy || run.Battle.Status != BattleStatus.Ongoing) return;
            if (ChoosingPreservation) return;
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
                yield return PlayPaidAway(played); // 버린 더미로 날아가지 않고 제출 자리에서 흐려지며 사라진다
                yield return FinishSequence(result.Status);
                yield break;
            }

            // 2) T105-D 손패 교체: 코어가 준 PileMoves(손패 버림 → 섞기 → 뽑기)를 순서대로 보인다. 새 손패는 굴림 동안 보이되 잠겨 있다.
            yield return PlayHandSwap(result);

            // 3) T105: 카드 결과 재생. 코어 Evaluation.Entries를 일어난 순서대로(주사위 사용 = 굴림 → 결과, 사건 = 추가 피해·방어도 변화 등)
            //    재생하고, 지금 처리하는 칸을 카드 주사위 칸 줄에서 빛낸다. 피해·방어도 숫자는 모두 코어 값이다(PlayCardEntries).
            yield return PlayCardEntries(result, played);
            var afterCard = battle.PlayerHealth + result.EnemyHealthLost - result.VictoryReward;
            var delta = afterCard - healthAfterPayment;
            if (!delta.IsZero)
            {
                healthMeter.Show(afterCard);
                FloatingText.Spawn(this, transform, BigNumberFormat.Signed(delta),
                    delta.Sign > 0 ? ArtPalette.Teal : ArtPalette.Blood, healthMeter.FloatAnchor, CameraPose.BattlePitch);
            }

            // 4) 적 인력: 중간 차감 계산 없이 코어 최종값으로 한 번에 갱신
            enemyInfo.SetManpower(battle.EnemyManpower);
            yield return new WaitForSecondsRealtime(0.45f);

            // 5) 낸 카드 버림(PlayedDiscarded). 손패 교체는 2)에서 PileMoves대로 끝났다 — 코어 값(Hand·DrawCount·DiscardPile)은 여기 동기화에만 쓴다.
            yield return PlayPlayedDiscard(result, played);
            drawPile.SetCount(battle.DrawCount);
            discardPile.SetCount(battle.DiscardPile.Count);

            // 보스 단계 전환(ART_BIBLE §6.10): ① 진행 멈춤(이 코루틴이 끝날 때까지 입력 잠금) ② 비네트·스포트라이트 Blood
            // ③ 스탠디 앞기울기·흔들림 ④ 바뀐 값(코어 PhaseTransition 그대로)을 간판에 넣고 Candle 번쩍 ⑤ 안내 간판 1초
            // ⑥ 외곽선 Blood·「2단계」 표식은 전투 끝까지 유지하고 재개.
            // 같은 카드의 앞 타격에서 전환되고 뒤 타격으로 이긴 경우(T71)는 전환 연출을 건너뛰고 바로 승리로 간다(아트 판단).
            if (result.PhaseTransition != null && result.Status != BattleStatus.Won)
            {
                var transition = result.PhaseTransition;
                StartCoroutine(PlayPhaseMood());
                if (enemyStandee != null) yield return enemyStandee.PlayPhaseShift();
                ShowOpponentDiceCount(battle.EnemyDiceFaces != null ? EnemyDeckDefinition.DiceCount : transition.CurrentAttackDiceCount);
                if (enemyInfo != null)
                {
                    ShowEnemyCount(transition.CurrentRemainingCount, result.EnemyTurn);
                    yield return enemyInfo.FlashPhaseValues();
                }

                ShowBanner(UiText.Get("battle.boss.phase", "보스가 본모습을 드러냅니다"), ArtPalette.Blood);
                if (enemyStandee != null) enemyStandee.MarkPhase();
                yield return new WaitForSecondsRealtime(1f);
                HideBanner();
            }

            // 6) 적 카운트
            if (result.EnemyAttacked)
            {
                ShowEnemyCount(0, result.EnemyTurn);
                yield return enemyInfo.PunchCount();
                yield return EnemyAttackSequence(result);
            }
            else if (result.Status == BattleStatus.Ongoing)
            {
                ShowEnemyCount(battle.RemainingEnemyCount);
                yield return enemyInfo.PunchCount();
            }

            if (battle.Status != BattleStatus.Ongoing)
            {
                if (battle.Status == BattleStatus.Won) yield return PlayVictory(result);
                yield return FinishSequence(battle.Status);
                yield break;
            }

            sequenceBusy = false;
            RefreshFromState();
        }

        // 반격으로 승리한 경우에도 적 턴 연출이 끝난 뒤 보상을 표시한다.
        private IEnumerator PlayVictory(BattleActionResult result)
        {
            var battle = run.Battle;
            if (enemyInfo != null) enemyInfo.Block.Show(BigInteger.Zero); // 쓰러진 적의 방패는 치운다
            if (enemyStandee != null) yield return enemyStandee.PlayKnockOut();
            if (result.DidOverkill)
            {
                if (enemyInfo != null) enemyInfo.ShowOverkill(); // T84: 인력은 0으로, 옆에 오버킬 표식(넘친 양 숫자 없음)
                ShowBanner(UiText.Get("battle.overkill", "오버킬"), ArtPalette.Candle);
                yield return new WaitForSecondsRealtime(0.6f);
            }

            // 이벤트 전투는 끝나면 체력이 전투 전으로 복원되고(BOSS_EVENT_1 §5) 승리 보상이 체력에 남지 않는다.
            // 전투 보상 「+n」을 띄우면 실제와 다른 숫자가 되므로 이벤트 전투에서는 띄우지 않는다(복원 값 표시는 API 대기).
            if (battle.GrantsVictoryReward) // 코어 판정(이벤트 전투는 false, T83)
            {
                FloatingText.Spawn(this, transform, BigNumberFormat.Signed(result.VictoryReward), ArtPalette.Candle,
                    healthMeter.FloatAnchor, CameraPose.BattlePitch);
                healthMeter.Show(battle.PlayerHealth);
            }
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
            yield return EnemyAttackSequence(result);

            if (run.Battle.Status != BattleStatus.Ongoing)
            {
                if (run.Battle.Status == BattleStatus.Won) yield return PlayVictory(result);
                yield return FinishSequence(run.Battle.Status);
                yield break;
            }

            sequenceBusy = false;
            RefreshFromState();
        }

        /// <summary>
        /// 카드 한 장의 결과 재생(T105, ART_BIBLE §6.13): 코어가 준 Evaluation.Entries를 **일어난 순서대로** 재생한다(<see cref="PlayEntries"/>).
        /// 주사위 사용(CardDieUse)은 그 번호 주사위를 굴려(재굴림·원래 눈과 지금 눈의 차이 포함) 결과를 보이고, 사건(CardEvent)은 종류별로 보인다.
        /// 지금 처리하는 칸은 카드의 주사위 칸 줄에서 빛나고, 재사용·중단(StoppedEarly)도 칸 줄에 표시한다.
        /// 숫자는 전부 코어 값이고 막힌 양·안 막힌 양·방어도 전후 값은 화면이 계산하지 않는다.
        /// </summary>
        private IEnumerator PlayCardEntries(BattleActionResult result, CardView played)
        {
            var evaluation = result.Evaluation;
            var strip = played != null ? played.DiceStrip : null;
            var side = new ReplaySide(playerDice, healthMeter.Block, enemyInfo.Block, strip, true,
                (stacksBefore, stacksAfter) => playerDice.ShowRerollStack(stacksAfter)); // 재굴림마다 코어가 준 남은 스택
            yield return PlayEntries(side, evaluation.Entries, new PerkRerollQueue(result.Rerolls));

            if (strip != null)
            {
                strip.SetActive(0);
                if (evaluation.StoppedEarly && side.LastDieNumber > 0) strip.SinkAfter(side.LastDieNumber);
            }

            // 카드가 끝난 뒤의 방어도는 코어 값으로 한 번 더 맞춘다(중간 표시와 어긋나지 않게).
            healthMeter.Block.Show(result.PlayerBlockAfterCard);
            enemyInfo.Block.Show(result.EnemyBlockAfterCard);
        }

        /// <summary>
        /// 기록 목록을 순서대로 재생한다(내 카드·적 카드 공용). 평가기는 before 단계 사건(예: 30602 방어도 차감)을 그 주사위의 사용 항목보다
        /// **먼저** 기록한다(사용 항목은 before 효과가 끝난 뒤에 쓰이므로). 규칙 순서는 굴림 → before → 결과라서, 사건 항목을 만나면
        /// 같은 주사위·같은 사용 순번(DieNumber·Pass)의 사용 항목이 뒤에 있는지 찾고 있으면 **그 굴림부터 먼저** 보인 뒤 사건을 재생한다.
        /// 그 사용 항목 차례에는 굴림을 건너뛰고 눈 보정과 결과만 보인다. 값은 계산하지 않고 번호만 맞춘다
        /// (after 단계 사건은 사용 항목 뒤에 기록되므로 뒤에서 같은 번호의 사용 항목을 못 찾고 그대로 재생된다).
        /// </summary>
        private IEnumerator PlayEntries(ReplaySide side, IReadOnlyList<CardRecord> entries, PerkRerollQueue perk)
        {
            var rolled = new HashSet<CardDieUse>();
            for (var i = 0; i < entries.Count; i++)
            {
                var record = entries[i];
                if (record is CardEvent)
                {
                    for (var j = i + 1; j < entries.Count; j++)
                    {
                        if (!(entries[j] is CardDieUse later) || later.DieNumber != record.DieNumber || later.Pass != record.Pass) continue;
                        if (rolled.Add(later))
                        {
                            if (side.Strip != null) side.Strip.SetActive(later.DieNumber);
                            yield return PlayDieRolls(side, later, perk);
                        }
                        break;
                    }
                }

                side.LastDieNumber = record.DieNumber;
                if (side.Strip != null) side.Strip.SetActive(record.DieNumber);
                if (record is CardDieUse use) yield return PlayDieUse(side, use, perk, rolled.Contains(use));
                else if (record is CardEvent entry) yield return PlayCardEvent(side, entry);
            }
        }

        /// <summary>
        /// 주사위 사용 1회의 굴림: 재사용(Pass ≥ 1)이면 칸에 「재사용」 표식과 함께 그 주사위가 한 번 더 튀고, 이어 굴림(재굴림 포함).
        /// </summary>
        private IEnumerator PlayDieRolls(ReplaySide side, CardDieUse use, PerkRerollQueue perk)
        {
            if (use.Pass > 0)
            {
                if (side.Strip != null) side.Strip.MarkReuse(use.DieNumber);
                yield return side.Dice.DieAt(use.DieNumber - 1).Pulse();
            }

            yield return side.Dice.PlayUseRolls(use, perk, side.OnRerollStack, Pace);
        }

        /// <summary>
        /// 주사위 사용 1회: 굴림(앞선 before 사건 때문에 이미 보였으면 건너뜀) → 눈 보정 → 결과.
        /// 공 결과는 적 위에 「-안 막힌 양」(Blood)과 막힌 양이 있으면 적 방패의 「막음 n」(BoneDim), 수 결과는 내 방패 「+n」(Teal).
        /// 적 편은 막힘이 미정(BlockKnown false)이라 공 결과를 상대 주사위 위 Blood 숫자(타격)로만 보인다.
        /// 효과가 결과 전에 적을 쓰러뜨려 결과가 없으면(HasResult false) 굴림과 보정만 보이고 끝낸다.
        /// </summary>
        private IEnumerator PlayDieUse(ReplaySide side, CardDieUse use, PerkRerollQueue perk, bool alreadyRolled)
        {
            if (!alreadyRolled) yield return PlayDieRolls(side, use, perk);
            yield return side.Dice.PlayUseAdjust(use);
            if (!use.HasResult) yield break;

            if (use.Kind == CardDieKind.Attack)
                yield return ShowDamage(side, use.DieNumber, use.Amount, use.Blocked, use.Unblocked, use.OpponentBlockAfter, null);
            else
                yield return side.OwnBadge.Bump(use.OwnBlockAfter, BigNumberFormat.Signed(use.BlockGained), ArtPalette.Teal, Pace);
        }
        /// <summary>
        /// 카드 사건 항목: 추가 피해 = Blood 「+n 추가 피해」, 추가 방어도 = Teal 「+n 추가 방어도」, 방어도 절반·차감 = 방패 숫자가 전후 값으로
        /// 바뀌고 「-n」(BoneDim), 무작위 피해 = 숫자가 잠깐 돌다 멈춤(도는 숫자는 장식, 멈춘 값이 코어 값).
        /// </summary>
        private IEnumerator PlayCardEvent(ReplaySide side, CardEvent entry)
        {
            switch (entry.Kind)
            {
                case CardEventKind.ExtraDamage:
                    yield return ShowDamage(side, entry.DieNumber, entry.Amount, entry.Blocked, entry.Unblocked, entry.OpponentBlockAfter,
                        UiText.Format("battle.hit.extra", "+{0} 추가 피해", BigNumberFormat.ToText(entry.Amount)));
                    break;
                case CardEventKind.RandomDamage:
                    yield return SpinNumber(side, entry.DieNumber);
                    yield return ShowDamage(side, entry.DieNumber, entry.Amount, entry.Blocked, entry.Unblocked, entry.OpponentBlockAfter, null);
                    break;
                case CardEventKind.ExtraBlock:
                    yield return side.OwnBadge.Bump(entry.BlockAfter,
                        UiText.Format("battle.block.extra", "+{0} 추가 방어도", BigNumberFormat.ToText(entry.Amount)),
                        ArtPalette.Teal, Pace);
                    break;
                case CardEventKind.HalveBlock:
                case CardEventKind.SpendBlock:
                    yield return side.OwnBadge.Bump(entry.BlockAfter, "-" + BigNumberFormat.ToText(entry.Amount),
                        ArtPalette.BoneDim, Pace);
                    break;
            }
        }

        /// <summary>
        /// 피해 한 번 표시. 플레이어 편: 적 스탠디가 맞고(안 막힌 양이 있을 때) 「-안 막힌 양」(label이 있으면 그 문구)이 뜨며,
        /// 막힌 양이 있으면 적 방패가 새 값(opponentBlockAfter, 코어)이 되고 「막음 n」이 뜬다. 0 피해는 흐린 「0」만.
        /// 적 편: 막힘 미정이라 상대 주사위 위에 Blood로 타격 숫자(label 또는 양)만 띄운다. 합은 결과 명판이 보인다.
        /// </summary>
        private IEnumerator ShowDamage(ReplaySide side, int dieNumber, BigInteger amount, BigInteger blocked,
            BigInteger unblocked, BigInteger opponentBlockAfter, string label)
        {
            side.HitCount++;
            if (!side.IsPlayer)
            {
                FloatingText.Spawn(this, transform, label ?? BigNumberFormat.ToText(amount), ArtPalette.Blood,
                    HitAnchor(side, dieNumber), CameraPose.BattlePitch, 4.5f);
                yield return Pause(0.2f);
                yield break;
            }

            if (enemyStandee == null) yield break;
            var anchor = HitAnchor(side, dieNumber);
            if (amount.Sign == 0)
            {
                FloatingText.Spawn(this, transform, BigNumberFormat.ToText(amount), ArtPalette.BoneDim, anchor, CameraPose.BattlePitch, 4f);
            }
            else
            {
                if (unblocked.Sign > 0) StartCoroutine(enemyStandee.PlayHit());
                if (label != null)
                    FloatingText.Spawn(this, transform, label, ArtPalette.Blood, anchor, CameraPose.BattlePitch, 4.5f);
                else if (unblocked.Sign > 0)
                    FloatingText.Spawn(this, transform, "-" + BigNumberFormat.ToText(unblocked), ArtPalette.Blood, anchor, CameraPose.BattlePitch, 6f);
            }

            if (blocked.Sign > 0 && side.OpponentBadge != null)
                yield return side.OpponentBadge.Bump(opponentBlockAfter,
                    UiText.Format("battle.hit.blocked", "막음 {0}", BigNumberFormat.ToText(blocked)), ArtPalette.BoneDim, Pace);
            yield return Pause(0.25f);
        }

        // 타격 숫자가 뜨는 자리: 플레이어 편은 적 스탠디 위(여러 번이면 옆으로 조금씩), 적 편은 그 상대 주사위 위.
        private Vector3 HitAnchor(ReplaySide side, int dieNumber)
        {
            if (!side.IsPlayer || enemyStandee == null) return side.Dice.DieTop(dieNumber);
            // 판 높이 60% 지점 앞 0.2(§6.14.2). 여러 번이면 옆으로 조금씩 띄운다.
            return enemyStandee.HitPoint + new Vector3(-0.5f + 0.35f * (side.HitCount % 4), 0f, 0f);
        }

        // 무작위 피해: 숫자가 잠깐 돌다 멈춘다. 도는 숫자는 장식이고 멈춘 뒤 ShowDamage가 코어 값을 보인다.
        private IEnumerator SpinNumber(ReplaySide side, int dieNumber)
        {
            var spin = PrimitiveFactory.Text(transform, "Spin", "0", 6f, ArtPalette.Blood, Vector3.zero, true);
            spin.transform.position = HitAnchor(side, dieNumber);
            spin.transform.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            for (var i = 0; i < 6; i++)
            {
                spin.text = BigNumberFormat.ToText(UnityEngine.Random.Range(0, 31));
                yield return Pause(0.05f);
            }

            Destroy(spin.gameObject);
        }

        // 빠르게 넘기기(ART_BIBLE §6.4.2·§6.13 공용): 연출 중 스페이스를 누르고 있으면 대기·굴림 시간이 짧아진다.
        private void UpdateFastForward()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            fastForward = sequenceBusy && keyboard != null && keyboard.spaceKey.isPressed;
        }

        private float Pace => fastForward ? 0.25f : 1f;

        private WaitForSecondsRealtime Pause(float seconds) => new WaitForSecondsRealtime(seconds * Pace);

        /// <summary>
        /// 적 공격(T67 후속, T105): 적 덱 행이면 적 방어도가 사라진(코어: 턴 시작 0) 뒤 카드별(Plays 순서) 기록을 재생한다 — 상대 주사위가 굴러
        /// 타격 숫자가 뜨고 적이 방어도를 얻으면 적 방패가 선다. 공격 주사위 적은 코어가 굴린 눈(EnemyAttackRolls)으로 굴러 멈춘다.
        /// 그 뒤 결과 명판(타격 합 → 피해, 내 방어도가 막았으면 한 줄 더), 스탠디가 앞으로 튀고, 체력이 줄어든 양(EnemyHealthLost)만큼 줄며,
        /// 내 방어도가 막았으면 「막음 n」 뒤 방벽으로 남은 방어도만 표시한다. 화면은 합·배율·막힌 양을 따로 계산하지 않는다.
        /// </summary>
        private IEnumerator EnemyAttackSequence(BattleActionResult result)
        {
            var battle = run.Battle;
            var turn = result.EnemyTurn;
            var rolls = result.EnemyAttackRolls;
            if (turn != null || (rolls != null && rolls.Count > 0))
            {
                if (turn != null)
                {
                    yield return enemyInfo.Block.Vanish(Pace);
                    var side = new ReplaySide(opponentDice, enemyInfo.Block, null, null, false, null);
                    // N45 적 카드 비행(§6.14.3): i번째 칸의 카드가 적 제출 자리로(0.3초) → 재생 → 적 버린 더미로(0.2초).
                    // 값은 결과 스냅샷(turn.Plays[i].Card)에서만 읽고, 칸의 카드와 다르면 지어내지 않고 날리기만 건너뛴다.
                    var submitPosition = BattleLayout.OnTable(BattleLayout.EnemySubmitSpot, 0.06f);
                    var lying = Quaternion.Euler(90f, 0f, 0f);
                    for (var play = 0; play < turn.Plays.Count; play++)
                    {
                        if (play > 0) yield return Pause(0.15f);
                        var flying = forecastRow != null ? forecastRow.TakeCard(play, turn.Plays[play].Card) : null;
                        if (flying != null)
                            yield return forecastRow.FlyTo(flying, submitPosition, lying, 0.85f, 0.3f * Pace, 0.35f);
                        yield return PlayEntries(side, turn.Plays[play].Evaluation.Entries, null);
                        if (flying != null)
                        {
                            yield return forecastRow.FlyTo(flying, forecastRow.DiscardTop, lying, 1f, 0.2f * Pace, 0.25f);
                            forecastRow.Dispose(flying);
                        }
                    }

                    enemyInfo.Block.Show(turn.EnemyBlockAfter);

                    // 행동 끝: 새 예고(결과 스냅샷 NextForecast)가 적 덱 더미에서 빈 칸으로 한 장씩(0.2초) 뒤집혀 들어온다.
                    if (forecastRow != null) yield return forecastRow.DealCards(turn.NextForecast, 0.2f * Pace);
                }
                else
                {
                    yield return opponentDice.PlayPlainRolls(rolls);
                }

                ShowAttackResult(result);
            }

            if (enemyStandee != null && result.EnemyHitTotal.Sign > 0) yield return enemyStandee.PlayAttack();
            var healthLost = result.EnemyHealthLost;
            if (healthLost.Sign > 0)
                FloatingText.Spawn(this, transform, "-" + BigNumberFormat.ToText(healthLost), ArtPalette.Blood,
                    healthMeter.FloatAnchor, CameraPose.BattlePitch);
            healthMeter.Show(battle.PlayerHealth - result.VictoryReward);
            enemyInfo.SetManpower(battle.EnemyManpower);
            if (healthMeter.Block.IsShown)
            {
                if (result.EnemyBlockedByPlayer.Sign > 0)
                    FloatingText.Spawn(this, transform,
                        UiText.Format("battle.hit.blocked", "막음 {0}", BigNumberFormat.ToText(result.EnemyBlockedByPlayer)),
                        ArtPalette.BoneDim, healthMeter.Block.FloatAnchor, CameraPose.BattlePitch, 2.8f, 0.8f);
                if (result.PlayerBlockAfter > 0) healthMeter.Block.Show(result.PlayerBlockAfter);
                else yield return healthMeter.Block.Vanish(Pace);
            }

            if (healthLost.Sign > 0) yield return Tween.Shake(healthMeter.transform, 0.08f, 0.25f);
            ShowEnemyCount(battle.RemainingEnemyCount);
            ShowEnemyForecast();
        }

        /// <summary>
        /// 「타격 합 S → 피해 D」(UI_TEXT_1, T91 문안). S는 코어 EnemyHitTotal(레버리지 전 타격 합), D는 코어 EnemyDamage(S × 레버리지, 올림,
        /// 내 방어도가 막기 전). 레버리지가 1이 아니면 배율과 「올림」을 함께 적는다. 내 방어도가 막았으면(EnemyBlockedByPlayer &gt; 0)
        /// 다음 줄에 「방어도로 막음 b · 체력 −h」(코어 EnemyBlockedByPlayer·EnemyHealthLost 그대로). 곱셈·올림·뺄셈은 화면이 하지 않는다.
        /// </summary>
        private void ShowAttackResult(BattleActionResult result)
        {
            var leverageTenths = run.Battle.LeverageTenths;
            var sum = result.EnemyHitTotal;
            var damage = result.EnemyDamage;

            var text = leverageTenths == 10
                ? UiText.Format("battle.enemy.attackResult", "타격 합 {0} → 피해 {1}",
                    BigNumberFormat.ToText(sum), BigNumberFormat.ToText(damage))
                : UiText.Format("battle.enemy.attackResultLeverage", "타격 합 {0} × {1} (올림) → 피해 {2}",
                    BigNumberFormat.ToText(sum), BigNumberFormat.Factor(leverageTenths, 10), BigNumberFormat.ToText(damage));
            var blocked = result.EnemyBlockedByPlayer.Sign > 0;
            if (blocked)
                text += "\n" + UiText.Format("battle.enemy.attackBlocked", "방어도로 막음 {0} · 체력 −{1}",
                    BigNumberFormat.ToText(result.EnemyBlockedByPlayer), BigNumberFormat.ToText(result.EnemyHealthLost));
            attackResultText.text = text;
            attackResultText.gameObject.SetActive(true);
            // 명판 폭 = 가장 긴 줄 폭 + 여백, 줄이 둘이면 높이도 늘린다. 오른쪽 끝은 고정(상대 주사위 구역을 침범하지 않음).
            attackResultText.ForceMeshUpdate();
            var width = Mathf.Max(2.4f, attackResultText.preferredWidth + 0.5f);
            var height = blocked ? 0.9f : 0.5f;
            attackResultBoard.localScale = new Vector3(width, height, attackResultBoard.localScale.z);
            var position = attackResultText.transform.position;
            attackResultText.transform.position = new Vector3(attackResultRightX - width * 0.5f, position.y, position.z);
        }

        /// <summary>더미 목록 간판이 열려 있으면 전투 입력(카드·벨·Esc 취소)을 막는다.</summary>
        private bool PileListOpen => (pileList != null && pileList.IsOpen) || Time.frameCount == pileListClosedFrame; // 닫는 클릭이 뒤 사물을 누르지 않게 그 프레임도 막음

        /// <summary>드로우·버린 더미 클릭(T77). 연출 중에는 열지 않는다.</summary>
        private void HookPileClicks()
        {
            if (pileClicksHooked || drawPile == null || discardPile == null) return;
            pileClicksHooked = true;
            drawPile.Clicked += () => OpenPileList(true);
            discardPile.Clicked += () => OpenPileList(false);
        }

        /// <summary>
        /// 더미 목록(T77): 드로우 더미는 코어 DrawPileCards를, 버린 더미는 DiscardPile을 같은 카드끼리 묶어
        /// 등급(강한→일반→기본) → 카드 ID 순으로 보인다. 드로우 더미는 정렬로 실제 순서를 숨기고 그 사실을 한 줄 적는다.
        /// 등급은 런 자신의 카탈로그 기준 코어 값(RunProgression.CardGradeRank: 강한 0, 일반 1, 기본·미등록 2).
        /// </summary>
        private void OpenPileList(bool draw)
        {
            if (run == null || run.Battle == null || sequenceBusy || PileListOpen || IsDragBusy || ChoosingPreservation) return;

            var battle = run.Battle;
            var cards = draw ? battle.DrawPileCards : battle.DiscardPile;
            var entries = CardListPanel.GroupAndSort(cards.Select(card => new CardListEntry(card.Definition, card)), run.CardGradeRank);
            var title = draw
                ? UiText.Format("deck.view.draw", "뽑을 카드 {0}장", BigNumberFormat.ToText(cards.Count))
                : UiText.Format("deck.view.discard", "버린 카드 {0}장", BigNumberFormat.ToText(cards.Count));
            var note = draw ? UiText.Get("deck.view.drawHint", "뽑을 순서는 보이지 않습니다") : null;

            hand.ClearSelection();
            HideBanner();
            healthMeter.HidePreview();
            pileList = CardListPanel.Open(transform, cam, catalog, CardListPanel.CenterInFront(cam), CameraPose.BattlePitch,
                title, entries, null, note, null, run.BaseCardFaceBonus);
            pileList.Closed += () => pileListClosedFrame = Time.frameCount;
        }

        private IEnumerator FinishSequence(BattleStatus status)
        {
            passBell.SetInteractable(false);
            healthMeter.Show(run.Battle.PlayerHealth);
            eventGoals.Show(run.CurrentEventBattleGoals); // 전투가 끝난 뒤 최종 판정(달성·실패)을 그대로 보인다
            if (status == BattleStatus.Won)
            {
                ShowBanner(UiText.Get("battle.result.won", "승리"), ArtPalette.Candle);

                // 이벤트 전투 승리(T83): 체력은 전투 전 값으로 복원된다. 코어가 준 복원 값(EventBattleRestoreHealth)으로
                // 「체력 35 → 30 (복원)」을 띄우고 간판을 복원 값으로 바꾼다. 목표 보상은 다음 보상 화면이 보인다.
                var restore = run.EventBattleRestoreHealth;
                if (restore.HasValue)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    FloatingText.Spawn(this, transform,
                        UiText.Format("battle.event.restored", "체력 {0} → {1} (복원)",
                            BigNumberFormat.ToText(run.Battle.PlayerHealth), BigNumberFormat.ToText(restore.Value)),
                        ArtPalette.Bone, healthMeter.FloatAnchor, CameraPose.BattlePitch, 3f, 2.2f); // 복원 문구는 읽을 수 있게 길게
                    healthMeter.Show(restore.Value);

                    // 목표를 모두 달성했고 체력 보상 선택지면 코어가 더해질 값을 준다(EventBattleHealthReward). 「+n」만 띄우고
                    // 최종 체력(복원 + 보상)은 화면이 더하지 않는다 — 다음 화면(보상·노드)이 코어 체력을 그대로 보인다.
                    // 같은 자리(FloatAnchor)에 겹치면 「→ 30」을 덮으므로 복원 문구(2.2초)가 사라진 뒤 띄우고, 1.6초 머물게 한다.
                    var reward = run.EventBattleHealthReward;
                    if (reward.HasValue)
                    {
                        yield return new WaitForSecondsRealtime(2.2f);
                        FloatingText.Spawn(this, transform, BigNumberFormat.Signed(reward.Value), ArtPalette.Candle,
                            healthMeter.FloatAnchor, CameraPose.BattlePitch, 4f, 1.6f);
                        yield return new WaitForSecondsRealtime(0.6f); // 아래 1.2초와 합쳐 +n이 끝까지 보인 뒤 화면을 넘긴다
                    }
                }
            }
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
            // 간판 폭 = 문구 폭 + 좌우 여백(PanelModels 루트 localScale이 크기·두께). 문구가 5.2를 넘으면 글자를 비례 축소해
            // 간판이 6.0을 넘지 않게 한다(맨 위 띠 안에 머물게).
            banner.fontSize = 2.45f;
            banner.ForceMeshUpdate();
            if (banner.preferredWidth > 5.2f)
            {
                banner.fontSize = 2.45f * 5.2f / banner.preferredWidth;
                banner.ForceMeshUpdate();
            }

            var width = Mathf.Clamp(banner.preferredWidth + 0.8f, 2f, 6f);
            bannerBoard.localScale = new Vector3(width, bannerBoard.localScale.y, bannerBoard.localScale.z);

            // 정예·보스 스탠디는 키가 커서 이름표(·2단계 표식)가 맨 위 띠까지 올라온다. 그때는 배너를 이름표 왼쪽에
            // 오른쪽 끝을 맞춰 둔다(720p 오른쪽 끝 약 x 540, 이름표 왼쪽 약 550). 일반 적은 가운데 그대로.
            var tall = enemyStandee != null && enemyStandee.Definition != null &&
                       (enemyStandee.Definition.Tier == EnemyTier.Elite || enemyStandee.Definition.Tier == EnemyTier.Boss);
            var x = tall ? -1.15f - width * 0.5f : 0f;
            var position = bannerRoot.position;
            bannerRoot.position = new Vector3(x, position.y, position.z);
        }

        private void HideBanner()
        {
            if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);
        }
    }
}
