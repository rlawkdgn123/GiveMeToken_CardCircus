using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BigInteger = System.Numerics.BigInteger;
using Game.App.Runs;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Battle
{
    /// <summary>레버리지 선택(ART_BIBLE §6.12): BattleReady에서 실제 적을 보이고 L을 고르게 한 뒤 콜백으로 넘긴다.</summary>
    public sealed partial class BattleScreen
    {
        private const int DefaultLeverageTenths = 10; // T111 시작 값 1.0

        private LeverageBoardView leverageBoard;
        private RunProgression leverageRun;
        private Action<int> onLeverageConfirmed;

        public bool IsChoosingLeverage => leverageBoard != null;

        /// <summary>
        /// 전투 시작 전 레버리지를 고른다. RunProgression이 BattleReady여야 한다. 범위·간격·보상 미리보기는 코어 값.
        /// 확정하면 간판을 치우고 onConfirm(tenths)를 한 번 부른다. 흐름이 그 값으로 StartBattle 뒤 Initialize를 부른다.
        /// 이벤트 전투(1.0 고정, T42)에는 부르지 않는다. 취소는 없다.
        /// </summary>
        public void ChooseLeverage(RunProgression progression, Action<int> onConfirm)
        {
            leverageRun = progression ?? throw new ArgumentNullException(nameof(progression));
            if (leverageRun.Phase != RunPhase.BattleReady || leverageRun.PendingEnemy == null)
                throw new InvalidOperationException("RunProgression must be in the BattleReady phase.");
            onLeverageConfirmed = onConfirm;

            // 샘플 표시를 끄고 실제 적·체력·주사위 면만 보인다(손패·패스 벨은 전투 시작 전이라 비활성).
            showSampleHand = false;
            if (sampleRoll != null) StopCoroutine(sampleRoll);
            sampleRoll = null;
            hand.SetCards(new List<HandEntry>(), leverageRun.BaseCardFaceBonus);
            passBell.SetInteractable(false);
            healthMeter.Show(leverageRun.Health);
            healthMeter.HidePreview();
            ShowEnemy(leverageRun.PendingEnemy);
            for (var i = 0; i < playerDice.Count && i < leverageRun.Dice.Count; i++) playerDice.SetFaces(i, leverageRun.Dice[i].Faces);
            playerDice.ShowReady();
            var enemy = leverageRun.PendingEnemy;
            var deck = enemy.Deck;
            for (var i = 0; i < opponentDice.Count; i++)
            {
                var faces = deck == null ? enemy.AttackFaces : deck.DiceFaces[i];
                opponentDice.SetFaces(i, faces.Select(face => (BigInteger)face).ToArray());
            }
            opponentDice.ShowReady();
            if (deck != null) enemyInfo.SetDeckFaces(deck.DiceFaces);
            // 전투가 개시되기 전에는 에디터 샘플 수치와 비어 있는 적 예고 칸을 가린다.
            if (forecastRow != null) forecastRow.gameObject.SetActive(false);
            drawPile.gameObject.SetActive(false);
            discardPile.gameObject.SetActive(false);
            passBell.gameObject.SetActive(false);

            if (leverageBoard != null) Destroy(leverageBoard.gameObject);
            leverageBoard = LeverageBoardView.Create(transform, BattleLayout.OnTable(new Vector2(0f, BattleLayout.HandZone.Center.y + 0.5f), 1.55f), CameraPose.BattlePitch,
                leverageRun.LeverageMinimumTenths, leverageRun.LeverageMaximumTenths, leverageRun.LeverageStepTenths,
                Mathf.Clamp(DefaultLeverageTenths, leverageRun.LeverageMinimumTenths, leverageRun.LeverageMaximumTenths));
            // 좁은 창은 양쪽 패널을 함께 축소한다. 아래 테두리까지 테이블 위에 두도록 카메라 쪽으로 당긴다.
            leverageBoard.transform.position -= cam.transform.forward * 0.50f;
            leverageBoard.transform.localScale = Vector3.one * Mathf.Min(0.95f, cam.aspect * 0.56f);
            leverageBoard.Changed += RefreshLeverageLines;
            RefreshLeverageLines(leverageBoard.Tenths);
        }

        private void RefreshLeverageLines(int tenths)
        {
            var factor = LeverageBoardView.Format(tenths);
            // 미리보기는 코어 값 그대로(화면이 곱하거나 올리지 않는다). 코어가 값을 주지 않으면 보상 줄을 비운다.
            var plain = leverageRun.PreviewVictoryReward(tenths, false);
            var overkill = leverageRun.PreviewVictoryReward(tenths, true);
            var rewardFactor = leverageRun.PreviewRewardFactorThousandths(tenths);
            var rewardLine = plain.HasValue && overkill.HasValue && rewardFactor.HasValue
                ? UiText.Format("battle.leverage.reward", "승리 보상 × {2} → {0} · 오버킬이면 {1}",
                    BigNumberFormat.ToText(plain.Value), BigNumberFormat.ToText(overkill.Value),
                    (rewardFactor.Value / 1000m).ToString("0.0##", CultureInfo.InvariantCulture))
                : string.Empty;
            leverageBoard.SetLines(
                UiText.Format("battle.leverage.damage", "적 공격 피해 × {0} (올림)", factor),
                rewardLine);
        }

        /// <summary>LateUpdate에서 부른다: 버튼·막대 클릭, ←→·휠 한 간격, Enter 확정.</summary>
        private void UpdateLeverageInput()
        {
            if (leverageBoard == null) return;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;

            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame) leverageBoard.Nudge(-1);
                if (keyboard.rightArrowKey.wasPressedThisFrame) leverageBoard.Nudge(1);
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    ConfirmLeverage();
                    return;
                }
            }

            if (mouse == null) return;
            var wheel = mouse.scroll.ReadValue().y;
            if (wheel > 0.01f) leverageBoard.Nudge(1);
            else if (wheel < -0.01f) leverageBoard.Nudge(-1);

            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (leverageBoard.IsDragging)
            {
                leverageBoard.Drag(ray, mouse.leftButton.isPressed);
                return;
            }
            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (Physics.Raycast(ray, out var hit, 200f) && leverageBoard.HandleClick(hit, out var confirmed) && confirmed)
                ConfirmLeverage();
        }

        private void ConfirmLeverage()
        {
            var tenths = leverageBoard.Tenths;
            Destroy(leverageBoard.gameObject);
            leverageBoard = null;
            var callback = onLeverageConfirmed;
            onLeverageConfirmed = null;
            leverageRun = null;
            callback?.Invoke(tenths);
        }
    }
}
