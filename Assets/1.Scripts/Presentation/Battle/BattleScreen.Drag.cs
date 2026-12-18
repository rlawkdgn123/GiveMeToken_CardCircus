using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 끌어서 내기(N45, ART_BIBLE §6.14.4, T124). 손패 카드를 끌어 제출선 위에 놓으면 지금과 같은 제출 경로
    /// (PlayCardSequence)로 간다. 결제하면 죽는 카드는 제출 자리 위에 띄운 채 확인 간판을 먼저 보이고, 「계속」일 때만 제출한다.
    /// 화면은 규칙을 계산하지 않는다: 치명 판정·결제 후 체력은 코어 PreviewCard 값 그대로.
    /// 누르고 떼기만 하면 선택만 한다(HandView). 키보드로 내는 입력은 이 코드에 없다(없는 것은 만들지 않았다).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float SubmitLineWidthShare = 0.7f; // 제출선 폭 = 테이블 폭의 70%

        private static bool dragHintDone; // 첫 끌기를 하면 이 실행 동안은 다시 띄우지 않는다

        private SubmitLineView submitLine;
        private FatalConfirmBoardView fatalBoard;
        private int fatalIndex = -1;
        private bool dragHooked;
        private Renderer[] submitOutlines;
        private Material[] submitOutlineNormal;
        private Material submitOutlineLit;
        private bool submitOutlineIsLit;
        private Transform dragHint;

        /// <summary>끄는 중이거나 확인 간판이 떠 있다. 이 동안 패스 벨·더미 클릭·손패 호버 미리보기는 받지 않는다.</summary>
        private bool IsDragBusy => (hand != null && (hand.IsDragging || hand.IsHolding)) || fatalBoard != null;

        /// <summary>제출선 Z: 내 주사위 줄 앞(플레이어 쪽) 가장자리.</summary>
        private static float SubmitLineZ => BattleLayout.PlayerDiceZone.Center.y - BattleLayout.PlayerDiceZone.Size.y * 0.5f;

        /// <summary>LateUpdate에서 부른다: 끌기 보조 표시(제출선 밝기·테두리)와 확인 간판 입력, 첫 안내 한 줄.</summary>
        private void UpdateDrag()
        {
            if (run == null || hand == null) return;
            if (!dragHooked) HookDrag();

            if (hand.IsDragging)
            {
                var lit = hand.IsOverLine;
                if (submitLine != null) submitLine.SetLit(lit);
                SetSubmitOutlineLit(lit);
            }

            UpdateFatalBoardInput();
            UpdateDragHint();
        }

        private void HookDrag()
        {
            dragHooked = true;
            hand.CanBeginDrag = CanBeginDrag;
            hand.IsOverSubmitLine = IsOverSubmitLine;
            hand.DragStarted += OnDragStarted;
            hand.DragEnded += OnDragEnded;
        }

        /// <summary>끌기를 시작해도 되는가: 연출 중·더미 목록·레버리지 간판·확인 간판·전투 종료면 안 된다(§6.14.4 막힘).</summary>
        private bool CanBeginDrag(int index)
        {
            if (!CanSubmitNow(index)) return false;
            if (!run.Battle.PreviewCard(index).HasSupportedEffect)
            {
                ShowBanner(UiText.Get("battle.card.unsupported", "아직 효과가 구현되지 않은 카드입니다"), ArtPalette.BoneDim);
                return false;
            }

            return true;
        }

        /// <summary>손패 클릭 제출이 쓰던 가드(sequenceBusy·PileListOpen·전투 진행 중)에 이 화면의 막힘을 더한 공통 조건.</summary>
        private bool CanSubmitNow(int index)
        {
            if (run == null || run.Battle == null || sequenceBusy || PileListOpen || IsChoosingLeverage || fatalBoard != null) return false;
            return run.Battle.Status == BattleStatus.Ongoing && index >= 0 && index < run.Battle.Hand.Count;
        }

        /// <summary>포인터가 가리키는 테이블 점이 제출선을 넘었는가(제출 구역과 그 앞 내 주사위 줄 위까지).</summary>
        private static bool IsOverSubmitLine(Vector3 tablePoint) =>
            tablePoint.z >= SubmitLineZ && Mathf.Abs(tablePoint.x) <= BattleLayout.TableWidth * 0.5f;

        private void OnDragStarted(int index)
        {
            dragHintDone = true;
            HideBanner();
            HideDragHint();
            EnsureSubmitLine();
            submitLine.SetVisible(true);

            // 체력 미리보기(§6.11)는 끌기 시작 때 띄운다. 값은 코어 미리보기 그대로.
            var battle = run.Battle;
            var preview = battle.PreviewCard(index);
            healthMeter.ShowPreview(battle.PlayerHealth, preview.HealthAfterPayment, preview.WouldBeFatal);
        }

        private void OnDragEnded(int index, bool overLine)
        {
            if (submitLine != null) submitLine.SetVisible(false);
            SetSubmitOutlineLit(false);

            // 선 아래·Esc·우클릭: 제출 없이 카드는 손패 제자리로 돌아간다(HandView가 0.2초 안팎으로 따라간다).
            if (!overLine || !CanSubmitNow(index))
            {
                healthMeter.HidePreview();
                hand.ClearSelection();
                return;
            }

            var preview = run.Battle.PreviewCard(index);
            if (!preview.HasSupportedEffect)
            {
                healthMeter.HidePreview();
                hand.ClearSelection();
                return;
            }

            if (preview.WouldBeFatal)
            {
                OpenFatalBoard(index);
                return;
            }

            StartCoroutine(PlayCardSequence(index, preview.HealthAfterPayment));
        }

        private void EnsureSubmitLine()
        {
            if (submitLine == null)
                submitLine = SubmitLineView.Create(transform, SubmitLineZ, BattleLayout.TableWidth * SubmitLineWidthShare);

            if (submitOutlines != null) return;
            // 제출 구역 테두리(BuildZoneOutlines가 만든 Submit.N/S/W/E)를 찾아 밝힐 때 재질만 바꾼다.
            var outlines = tableRoot != null ? tableRoot.Find("ZoneOutlines") : null;
            var found = new List<Renderer>();
            if (outlines != null)
            {
                foreach (Transform child in outlines)
                {
                    if (!child.name.StartsWith(BattleLayout.SubmitZone.Name + ".")) continue;
                    var renderer = child.GetComponent<Renderer>();
                    if (renderer != null) found.Add(renderer);
                }
            }

            submitOutlines = found.ToArray();
            submitOutlineNormal = new Material[submitOutlines.Length];
            for (var i = 0; i < submitOutlines.Length; i++) submitOutlineNormal[i] = submitOutlines[i].sharedMaterial;
            submitOutlineLit = MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Candle, 0.9f), transparent: true);
        }

        private void SetSubmitOutlineLit(bool lit)
        {
            if (submitOutlines == null || submitOutlineIsLit == lit) return;
            submitOutlineIsLit = lit;
            for (var i = 0; i < submitOutlines.Length; i++)
                submitOutlines[i].sharedMaterial = lit ? submitOutlineLit : submitOutlineNormal[i];
        }

        // ───────────────────────── 사망 경고 확인 간판 ─────────────────────────

        /// <summary>
        /// 결제하면 죽는 카드를 선 위에 놓았다: 결제하지 않고 카드를 제출 자리 위에 붙들어 두고 확인 간판을 띄운다.
        /// 코어에는 치명 거부가 없으므로 확인은 PlayCardSequence 호출 앞에서 이 화면이 한다.
        /// </summary>
        private void OpenFatalBoard(int index)
        {
            fatalIndex = index;
            // 낸 카드를 눕히는 것은 「계속」 뒤 PlayCardSequence가 한다. 확인 중에는 카드가 제출 자리 위에 선 채로 뜨고(시작 값: 앵커 위 1.0),
            // 간판은 그 위에 둔다(시작 값: 카드 위 1.45). 두 값 모두 720p·1080p 캡처로 조정한다.
            var hold = submitAnchor.position + new Vector3(0f, 1.0f, 0f);
            hand.HoldAt(index, hold);
            fatalBoard = FatalConfirmBoardView.Create(transform, hold + new Vector3(0f, 1.45f, -0.2f), CameraPose.BattlePitch);
        }

        private void UpdateFatalBoardInput()
        {
            if (fatalBoard == null) return;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if ((mouse != null && mouse.rightButton.wasPressedThisFrame) || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                CancelFatal();
                return;
            }

            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 200f) || !fatalBoard.TryHit(hit, out var proceed)) return;
            if (proceed) ConfirmFatal();
            else CancelFatal();
        }

        private void ConfirmFatal()
        {
            var index = fatalIndex;
            CloseFatalBoard();
            if (!CanSubmitNow(index))
            {
                hand.ReleaseHold();
                healthMeter.HidePreview();
                return;
            }

            StartCoroutine(PlayCardSequence(index, run.Battle.PreviewCard(index).HealthAfterPayment));
        }

        private void CancelFatal()
        {
            CloseFatalBoard();
            hand.ReleaseHold();
            hand.ClearSelection();
            healthMeter.HidePreview();
        }

        private void CloseFatalBoard()
        {
            if (fatalBoard != null) Destroy(fatalBoard.gameObject);
            fatalBoard = null;
            fatalIndex = -1;
        }

        // ───────────────────────── 첫 안내 ─────────────────────────

        /// <summary>첫 전투 첫 손패에서만 손패 위에 한 줄 안내(battle.drag.hint). 카드를 한 장 끌거나 내면 사라진다.</summary>
        private void UpdateDragHint()
        {
            var battle = run.Battle;
            var show = !dragHintDone && battle != null && battle.Status == BattleStatus.Ongoing && battle.CardsSubmitted == 0 &&
                       run.CompletedGeneralBattles == 0 && !sequenceBusy && !PileListOpen && !IsDragBusy && hand.Count > 0;
            if (!show)
            {
                HideDragHint();
                return;
            }

            if (dragHint == null) dragHint = BuildDragHint();
            dragHint.gameObject.SetActive(true);
        }

        private void HideDragHint()
        {
            if (dragHint != null) dragHint.gameObject.SetActive(false);
        }

        // 두께 있는 간판(UI 패널 3D 규칙) + 앞면 글자. 자리는 손패 줄 위(시작 값, 캡처로 조정).
        private Transform BuildDragHint()
        {
            var root = PrimitiveFactory.Empty(transform, "DragHint");
            root.transform.position = BattleLayout.OnTable(BattleLayout.HandZone.Center, 3.0f) + new Vector3(0f, 0f, 0.6f);
            root.transform.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            var text = PrimitiveFactory.Text(root.transform, "DragHintText",
                UiText.Get("battle.drag.hint", "카드를 끌어 제출선 위에 놓으세요"), 2.2f, ArtPalette.Bone, new Vector3(0f, 0f, -0.03f), true);
            text.ForceMeshUpdate();
            if (text.preferredWidth > 5.2f)
            {
                text.fontSize *= 5.2f / text.preferredWidth;
                text.ForceMeshUpdate();
            }

            var width = Mathf.Clamp(text.preferredWidth + 0.8f, 2f, 6f);
            PanelModels.Create(root.transform, "DragHintBoard", new Vector2(width, 0.46f), new Vector3(0f, 0f, 0.01f), ArtPalette.Soot, 0.1f);
            return root.transform;
        }
    }
}
