using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App.Runs;
using Game.Core.Events;
using Game.Presentation.Art;
using Game.Presentation.Battle;
using Game.Presentation.Common;
using Game.Presentation.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Events
{
    /// <summary>
    /// 이벤트 화면(ART_BIBLE §6.8, P10): RunPhase.Event = 두루마리 + 선택지 간판 1~2장, RunPhase.EventReward = 보상 고르기
    /// (카드 = 카드 목록 선택, 주사위 개조 = 상품 간판 → 주사위·면 고르기). 이벤트 전투 자체는 Battle 씬.
    /// 목표 한도·보상·비용·후보·대상은 전부 코어 값이고 화면은 정하지 않는다. 씬 흐름(GameFlow)이 Initialize를 부르고,
    /// 화면은 코어 명령 뒤 0.5초 Void 페이드아웃이 끝나면 onDone을 한 번 부른다(다음 씬은 흐름이 RunPhase로 정함).
    /// </summary>
    public sealed class EventScreen : MonoBehaviour
    {
        private const float TableWidth = 18f;
        private const float TableDepth = 11f;
        private const float CameraDistance = 15f;
        private const float FadeSeconds = 0.5f;
        private const float OptionWidth = 2.6f;
        private const float OptionHeight = OptionWidth * 7f / 5f; // 선택지 간판 카드 5:7
        private static readonly Vector3 HealthSpot = new Vector3(-4.85f, 0.75f, -3.55f); // 상점·노드 화면과 같은 좌하단

        private static readonly Vector3 Target = new Vector3(0f, 1.7f, 0.4f); // 선 간판(높이 약 3.7)과 두루마리가 화면 가운데에 온다

        [SerializeField] private ArtSlotCatalog catalog;
        [SerializeField] private Camera targetCamera;

        private Camera cam;
        private RunProgression run;
        private Action onDone;
        private bool busy;
        private bool finished;

        private Transform stageRoot;
        private Renderer fadeRenderer;
        private MaterialPropertyBlock fadeBlock;
        private HealthMeterView healthMeter;
        private readonly EventTextSource texts = new EventTextSource();

        // 선택지
        private readonly Dictionary<Collider, int> optionHits = new Dictionary<Collider, int>();
        private readonly Dictionary<int, Transform> optionCards = new Dictionary<int, Transform>();
        private readonly Dictionary<int, Vector3> optionHomes = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, TextMeshPro> optionWarnings = new Dictionary<int, TextMeshPro>();
        private int hoveredOption = -1;
        private int pendingFatalOption = -1;
        private Transform fatalRoot;
        private Collider fatalContinue;

        // 보상
        private CardListPanel cardPanel;
        private bool cardPicked;
        private readonly Dictionary<Collider, int> productHits = new Dictionary<Collider, int>();
        private readonly Dictionary<Collider, EventModificationTarget> targetHits = new Dictionary<Collider, EventModificationTarget>();
        private GameObject rewardTitle;
        private Transform targetRoot;
        private int pendingProduct = -1;

        private void Awake()
        {
            MaterialLibrary.Configure(catalog);
            BattleTableArt.RegisterAll();
            BattleCardArt.RegisterAll(); // 보상 카드 목록이 전투 카드(Card.Face.Battle·Card.Art·Card.Cost)를 그린다. 전투·상점을 거치지 않고 열리면 등록이 없어 분홍 칸이 된다
            cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camObject.AddComponent<Camera>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ArtPalette.Void;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80f;
            CameraPose.Orbit(Target, CameraDistance, CameraPose.SelectPitch).ApplyTo(cam);

            BuildTable();
            BuildLights();
            BuildFade();
            stageRoot = PrimitiveFactory.Empty(transform, "Stage").transform;
        }

        /// <summary>런 상태(Event 또는 EventReward)에 맞는 단계로 연다. onFinished는 코어 명령 뒤 페이드아웃이 끝나면 한 번 불린다.</summary>
        public void Initialize(RunProgression progression, Action onFinished)
        {
            run = progression ?? throw new ArgumentNullException(nameof(progression));
            onDone = onFinished;
            StopAllCoroutines();
            busy = false;
            finished = false;
            ClearStage();
            SetFade(1f);
            StartCoroutine(Tween.Run(FadeSeconds, Ease.Linear, t => SetFade(1f - t)));

            healthMeter = HealthMeterView.Create(stageRoot, catalog, HealthSpot, CameraPose.SelectPitch);
            healthMeter.Show(run.Health);

            switch (run.Phase)
            {
                case RunPhase.Event:
                    BuildOptions();
                    break;
                case RunPhase.EventReward:
                    BuildReward();
                    break;
                default:
                    throw new InvalidOperationException($"Event screen cannot show phase {run.Phase}.");
            }
        }

        private void Update()
        {
            if(SettingsOverlay.Blocked)return;
            if (run == null || busy || finished) return;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null) return;

            var hit = Raycast(mouse.position.ReadValue());
            var clicked = mouse.leftButton.wasPressedThisFrame;
            var cancel = mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);

            if (optionHits.Count > 0) UpdateOptionInput(hit, clicked, cancel);
            else if (targetRoot != null) UpdateTargetInput(hit, clicked, cancel);
            else if (productHits.Count > 0 && clicked && hit != null && productHits.TryGetValue(hit, out var product))
                StartCoroutine(Busy(ShowTargets(product)));
        }

        // ───────────────────────── 선택지 (RunPhase.Event) ─────────────────────────

        private void BuildOptions()
        {
            var definition = run.CurrentEvent;
            if (definition == null)
            {
                // 이벤트 데이터가 없는 런(EventRewardChoiceCount == 0): 코어 규칙대로 바로 끝낸다.
                // 데이터는 있는데 이번 노드에 배정된 이벤트가 없으면 코어에 끝낼 명령이 없으므로 숨기지 않고 알린다.
                if (run.EventRewardChoiceCount > 0)
                    throw new InvalidOperationException("Event data exists but this event node has no assigned event.");
                run.CompleteUnconfiguredEvent();
                StartCoroutine(Busy(FadeOutAndFinish(0.3f)));
                return;
            }

            var balance = run.CurrentEventBalance
                ?? throw new InvalidOperationException("Event phase has no chapter event balance.");
            var rewardChoices = run.EventRewardChoiceCount;
            if (rewardChoices <= 0)
                throw new InvalidOperationException("Event data must define a positive reward choice count.");

            BuildScroll(texts.GetName(definition));
            var count = definition.Options.Count;
            for (var i = 0; i < count; i++)
            {
                var x = count == 1 ? 0f : (i == 0 ? -1f : 1f) * (OptionWidth * 0.5f + 0.4f);
                BuildOptionCard(i, definition.Options[i], balance, rewardChoices, new Vector3(x, OptionHeight * 0.5f + 0.1f, 0.2f));
            }
        }

        /// <summary>두루마리(§6.8): Bone 사각 + 양끝 Rail 원기둥, 위에 이벤트 제목.</summary>
        private void BuildScroll(string title)
        {
            var scroll = PrimitiveFactory.Empty(stageRoot, "Scroll").transform;
            scroll.SetPositionAndRotation(new Vector3(0f, OptionHeight + 0.45f, 1.2f), Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f));
            const float w = 6.4f;
            const float h = 0.9f;
            PrimitiveFactory.Quad(scroll, "Paper", new Vector2(w, h), MaterialLibrary.Unlit(ArtPalette.Bone), new Vector3(0f, 0f, 0.02f));
            foreach (var side in new[] { -1f, 1f })
            {
                var rod = PrimitiveFactory.Cylinder(scroll, "Rod", 0.22f, h + 0.25f, MaterialLibrary.Lit(ArtPalette.Rail),
                    new Vector3(side * (w * 0.5f + 0.08f), 0f, 0f));
                rod.transform.localRotation = Quaternion.identity;
            }

            PrimitiveFactory.Text(scroll, "Title", title, 3.2f, ArtPalette.Soot, new Vector3(0f, 0f, -0.02f), true);
        }

        /// <summary>선택지 간판 카드: 종류 글자 / (교환) 비용 줄 / 목표 줄 / 보상 줄(아이콘 도형 + 글자).</summary>
        private void BuildOptionCard(int index, EventOption option, EventChapterBalance balance, int rewardChoices, Vector3 position)
        {
            var card = PrimitiveFactory.Empty(stageRoot, $"Option{index}").transform;
            card.SetPositionAndRotation(position, Quaternion.Euler(CameraPose.SelectPitch * 0.5f, 0f, 0f));
            var board = PanelModels.Create(card, "Board", new Vector2(OptionWidth, OptionHeight), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.1f);
            optionHits[board.AddComponent<BoxCollider>()] = index; // 간판 루트 localScale이 크기라 단위 상자가 간판을 덮는다
            optionCards[index] = card;
            optionHomes[index] = position;

            var y = OptionHeight * 0.5f - 0.4f;
            var battle = option.Kind == EventOptionKind.Battle;
            Line(card, battle ? UiText.Get("event.kind.battle", "전투") : UiText.Get("event.kind.trade", "교환"), 3.0f,
                battle ? ArtPalette.Mustard : ArtPalette.Teal, ref y, true);
            y -= 0.1f;

            if (!battle)
                Line(card, UiText.Format("event.trade.costLine", "체력 −{0}", BigNumberFormat.ToText(balance.TradeCost)), 2.4f,
                    ArtPalette.Blood, ref y, true);
            foreach (var goal in option.Goals)
                Line(card, texts.DescribeGoalLine(goal, balance), 1.9f, ArtPalette.Bone, ref y);

            y -= 0.15f;
            RewardIcon(card, option.Reward, balance, new Vector3(-OptionWidth * 0.5f + 0.35f, y, -0.02f));
            var reward = PrimitiveFactory.Text(card, "Reward", texts.DescribeRewardLine(option.Reward, balance, rewardChoices),
                1.9f, ArtPalette.Candle, new Vector3(0.2f, y, -0.02f), true);
            reward.textWrappingMode = TextWrappingModes.Normal;
            reward.rectTransform.sizeDelta = new Vector2(OptionWidth - 0.8f, 0.8f);

            // 사망 경고 줄은 간판 아래쪽 안에 둔다(교환 간판은 목표 줄이 없어 자리가 남는다). 평소에는 빈 글자.
            var warning = PrimitiveFactory.Text(card, "Warning", string.Empty, 1.7f, ArtPalette.Blood,
                new Vector3(0f, -OptionHeight * 0.5f + 0.95f, -0.02f), true);
            warning.textWrappingMode = TextWrappingModes.Normal;
            warning.rectTransform.sizeDelta = new Vector2(OptionWidth - 0.3f, 0.6f);
            optionWarnings[index] = warning;
        }

        /// <summary>보상 아이콘(§6.8): 체력 = Blood 원, 카드 = 카드 윤곽(강한 카드는 Candle 테두리), 주사위 개조 = 주사위 윤곽.</summary>
        private static void RewardIcon(Transform parent, string reward, EventChapterBalance balance, Vector3 localPosition)
        {
            if (EventRules.HealthReward(reward, balance).HasValue)
            {
                var disc = PrimitiveFactory.Cylinder(parent, "HealthIcon", 0.36f, 0.02f, MaterialLibrary.Unlit(ArtPalette.Blood), localPosition);
                disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                return;
            }

            if (reward == EventRewardKind.Modification)
            {
                PrimitiveFactory.Quad(parent, "DieIcon", new Vector2(0.36f, 0.36f), MaterialLibrary.Unlit(ArtPalette.Bone), localPosition);
                PrimitiveFactory.Quad(parent, "DieIconPip", new Vector2(0.08f, 0.08f), MaterialLibrary.Unlit(ArtPalette.Soot),
                    localPosition + new Vector3(0f, 0f, -0.01f));
                return;
            }

            var strong = reward == EventRewardKind.StrongCard;
            PrimitiveFactory.Quad(parent, "CardIconEdge", new Vector2(0.3f, 0.42f),
                MaterialLibrary.Unlit(strong ? ArtPalette.Candle : ArtPalette.BoneDim), localPosition + new Vector3(0f, 0f, 0.005f));
            PrimitiveFactory.Quad(parent, "CardIcon", new Vector2(0.24f, 0.36f), MaterialLibrary.Unlit(ArtPalette.Bone), localPosition);
        }

        private void UpdateOptionInput(Collider hit, bool clicked, bool cancel)
        {
            var index = hit != null && optionHits.TryGetValue(hit, out var found) ? found : -1;
            if (index != hoveredOption)
            {
                if (hoveredOption >= 0) Lift(hoveredOption, false);
                hoveredOption = index;
                if (hoveredOption >= 0) Lift(hoveredOption, true);
                // 사망 경고 중에는 경고 대상 간판의 체력 미리보기를 유지한다.
                ShowPaymentPreview(pendingFatalOption >= 0 ? pendingFatalOption : hoveredOption);
            }

            if (pendingFatalOption >= 0)
            {
                // 사망 경고 중: 「계속」만 진행, 「취소」·Esc·우클릭·그 밖의 클릭은 경고를 닫는다.
                if (clicked && hit != null && hit == fatalContinue)
                {
                    var chosen = pendingFatalOption;
                    StartCoroutine(Busy(Choose(chosen)));
                }
                else if (cancel || clicked)
                {
                    ClearFatal();
                    ShowPaymentPreview(hoveredOption);
                }

                return;
            }

            if (clicked && index >= 0) TryChoose(index);
        }

        private void Lift(int index, bool on)
        {
            optionCards[index].position = optionHomes[index] + (on ? new Vector3(0f, 0.12f, 0f) : Vector3.zero);
        }

        /// <summary>교환 선택지에 올리면 체력 간판에 결제 뒤 체력 미리보기(§6.11: 0 이하면 Blood로 사망 경고).</summary>
        private void ShowPaymentPreview(int index)
        {
            var preview = index >= 0 ? run.PreviewEventPayment(index) : null;
            if (preview.HasValue) healthMeter.ShowPreview(run.Health, preview.Value.HealthAfterPayment, preview.Value.WouldBeFatal);
            else healthMeter.HidePreview();
        }

        private void TryChoose(int index)
        {
            // §6.11: 결제 뒤 체력이 0 이하이면 금지가 아니라 경고 — 간판 안쪽 아래에 공통 경고 줄(warning.fatal.line)과
            // 「계속」「취소」(warning.fatal.continue·cancel)를 띄우고, 「계속」을 눌러야 진행한다(공통 키만 사용, T108·T109).
            var preview = run.PreviewEventPayment(index);
            if (preview.HasValue && preview.Value.WouldBeFatal)
            {
                pendingFatalOption = index;
                optionWarnings[index].text = ShopStrings.FatalLine;
                // 간판 몸체 콜라이더보다 카메라 쪽에 두어 광선이 버튼에 먼저 닿게 한다(z −0.1).
                fatalRoot = PrimitiveFactory.Empty(optionCards[index], "FatalConfirm",
                    new Vector3(0f, -OptionHeight * 0.5f + 0.5f, -0.1f)).transform;
                fatalContinue = SmallButton(fatalRoot, "Continue", ShopStrings.Continue, ArtPalette.Blood, new Vector3(-0.65f, 0f, 0f));
                SmallButton(fatalRoot, "Cancel", ShopStrings.Cancel, ArtPalette.Bone, new Vector3(0.65f, 0f, 0f));
                return;
            }

            StartCoroutine(Busy(Choose(index)));
        }

        private void ClearFatal()
        {
            if (pendingFatalOption >= 0 && optionWarnings.TryGetValue(pendingFatalOption, out var warning)) warning.text = string.Empty;
            if (fatalRoot != null) Destroy(fatalRoot.gameObject);
            fatalRoot = null;
            fatalContinue = null;
            pendingFatalOption = -1;
        }

        private static Collider SmallButton(Transform parent, string name, string text, Color32 color, Vector3 localPosition)
        {
            var board = PanelModels.Create(parent, name, new Vector2(1.15f, 0.45f), localPosition + new Vector3(0f, 0f, 0.01f), ArtPalette.Rail, 0.07f);
            PrimitiveFactory.Text(parent, name + "Label", text, 2f, color, localPosition + new Vector3(0f, 0f, -0.03f), true);
            return board.AddComponent<BoxCollider>(); // 간판 루트 localScale이 크기라 단위 상자가 간판을 덮는다
        }

        private IEnumerator Choose(int index)
        {
            ClearFatal();
            healthMeter.HidePreview();
            var before = run.Health;
            if (!run.TryChooseEventOption(index))
            {
                yield return Tween.Shake(optionCards[index], 0.08f, 0.3f);
                yield break;
            }

            // 고른 간판만 남기고 나머지는 가라앉힌다.
            foreach (var pair in optionCards.Where(p => p.Key != index).ToList())
                StartCoroutine(Tween.Move(pair.Value, pair.Value.position + new Vector3(0f, -0.4f, 1.2f), 0.3f, Ease.OutCubic));
            optionHits.Clear();

            switch (run.Phase)
            {
                case RunPhase.Battle:
                    yield return new WaitForSeconds(0.3f); // 이벤트 전투: Battle 씬으로(흐름이 정함)
                    break;
                case RunPhase.EventReward:
                    yield return ShowHealthChange(before);
                    yield return new WaitForSeconds(0.4f);
                    ClearStage(keepHealth: true);
                    BuildReward();
                    yield break;
                default:
                    // 체력 보상 교환은 코어가 바로 끝낸다(다음은 노드 선택), 사망이면 흐름이 사망 처리.
                    yield return ShowHealthChange(before);
                    yield return new WaitForSeconds(0.6f);
                    break;
            }

            yield return FadeOutAndFinish(0f);
        }

        /// <summary>체력이 바뀌었으면 「체력 a → b」를 띄우고 간판을 코어 체력으로 바꾼다(두 숫자 모두 코어 값).</summary>
        private IEnumerator ShowHealthChange(BigInteger before)
        {
            var after = run.Health;
            if (after == before) yield break;
            FloatingText.Spawn(this, stageRoot,
                UiText.Format("event.health.change", "체력 {0} → {1}", BigNumberFormat.ToText(before), BigNumberFormat.ToText(after)),
                after < before ? ArtPalette.Blood : ArtPalette.Candle, healthMeter.FloatAnchor, CameraPose.SelectPitch, 3f, 1.6f);
            healthMeter.Show(after);
            yield return new WaitForSeconds(1.2f);
        }

        // ───────────────────────── 보상 (RunPhase.EventReward) ─────────────────────────

        private void BuildReward()
        {
            if (run.EventCardChoices.Count > 0) OpenCardChoices();
            else if (run.EventModificationChoices.Count > 0) BuildProducts();
            else throw new InvalidOperationException("Event reward has no choices.");
        }

        /// <summary>카드 보상(§6.8): 카드 목록 간판 선택 모드. 닫기만 하면 다시 연다(고르기 전에는 못 넘어감).</summary>
        private void OpenCardChoices()
        {
            cardPicked = false;
            var entries = run.EventCardChoices.Select(card => new CardListEntry(card)).ToList();
            cardPanel = CardListPanel.Open(transform, cam, catalog, CardListPanel.CenterInFront(cam), CameraPose.SelectPitch,
                UiText.Get("event.reward.pickCard", "보상 카드를 한 장 고르세요"), entries,
                index => StartCoroutine(Busy(PickCard(index))), null, null, run.BaseCardFaceBonus);
            cardPanel.RequirePick();
            cardPanel.Closed += () =>
            {
                if (!cardPicked && !finished) OpenCardChoices();
            };
        }

        private IEnumerator PickCard(int index)
        {
            cardPicked = true;
            run.ChooseEventCard(index);
            cardPanel.Close();
            yield return new WaitForSeconds(0.2f);
            yield return FadeOutAndFinish(0f);
        }

        /// <summary>주사위 개조 보상: 상품 간판(이름·효과)을 가로로 펼치고, 고르면 대상 주사위·면 고르기로.</summary>
        private void BuildProducts()
        {
            var products = run.EventModificationChoices;
            var names = new DefaultShopTextSource();
            var title = PrimitiveFactory.Text(stageRoot, "RewardTitle", UiText.Get("event.reward.pickMod", "주사위 개조를 하나 고르세요"),
                3f, ArtPalette.Mustard, new Vector3(0f, OptionHeight + 0.3f, 1.2f), true);
            title.transform.rotation = Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f);
            rewardTitle = title.gameObject;

            for (var i = 0; i < products.Count; i++)
            {
                var x = (i - (products.Count - 1) * 0.5f) * (OptionWidth + 0.4f);
                var card = PrimitiveFactory.Empty(stageRoot, $"Product{i}").transform;
                card.SetPositionAndRotation(new Vector3(x, OptionHeight * 0.5f + 0.1f, 0.2f), Quaternion.Euler(CameraPose.SelectPitch * 0.5f, 0f, 0f));
                var board = PanelModels.Create(card, "Board", new Vector2(OptionWidth, OptionHeight), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.1f);
                productHits[board.AddComponent<BoxCollider>()] = i;
                var y = OptionHeight * 0.5f - 0.5f;
                Line(card, names.ModificationName(products[i].Id), 2.4f, ArtPalette.Bone, ref y, true);
                Line(card, names.ModificationEffect(products[i].Id), 1.8f, ArtPalette.BoneDim, ref y);
                DieFace(card, new Vector3(0f, -0.75f, -0.02f), 1.1f);
            }
        }

        /// <summary>주사위 개조 상품이라는 그림(눈 5). 상점 개조 상품과 같은 뜻이다.</summary>
        private static void DieFace(Transform parent, Vector3 center, float size)
        {
            PrimitiveFactory.Quad(parent, "Die", new Vector2(size, size), MaterialLibrary.Unlit(ArtPalette.Bone), center);
            var pip = MaterialLibrary.Unlit(ArtPalette.Soot);
            for (var x = -1; x <= 1; x++)
            for (var y = -1; y <= 1; y++)
                if (Mathf.Abs(x) == Mathf.Abs(y))
                    PrimitiveFactory.Quad(parent, "Pip", new Vector2(size * 0.15f, size * 0.15f), pip,
                        center + new Vector3(x * size * 0.27f, y * size * 0.27f, -0.01f));
        }

        private void SetProductsVisible(bool visible)
        {
            rewardTitle.SetActive(visible);
            foreach (var hit in productHits.Keys) hit.transform.parent.gameObject.SetActive(visible);
        }

        /// <summary>대상 고르기: 주사위를 줄로, 각 줄에 면 6개. 코어가 준 대상(GetEventModificationTargets)만 Mustard로 누를 수 있다.</summary>
        private IEnumerator ShowTargets(int product)
        {
            targetHits.Clear();
            SetProductsVisible(false);
            var targets = run.GetEventModificationTargets(product);
            var wholeDie = targets.Count > 0 && !targets[0].FaceIndex.HasValue;

            targetRoot = PrimitiveFactory.Empty(stageRoot, "Targets").transform;
            targetRoot.SetPositionAndRotation(new Vector3(0f, 2.75f, 0.2f), Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f));
            PanelModels.Create(targetRoot, "TargetBoard", new Vector2(8.3f, 5.3f), new Vector3(0f, -0.1f, 0.12f), ArtPalette.Soot, 0.1f);
            var hint = PrimitiveFactory.Text(targetRoot, "Hint",
                (wholeDie ? ShopStrings.ChooseDie : ShopStrings.ChooseFace) + "   " + ShopStrings.CancelHint, 2.2f, ArtPalette.Mustard,
                new Vector3(0f, 1.9f, -0.02f), true);
            hint.textWrappingMode = TextWrappingModes.NoWrap;

            var dice = run.Dice;
            for (var d = 0; d < dice.Count; d++)
            {
                var rowY = 1.1f - d * 0.75f;
                var label = PrimitiveFactory.Text(targetRoot, $"Die{d}", UiText.Format("event.mod.die", "{0}번 주사위", BigNumberFormat.ToText(d + 1)),
                    2f, ArtPalette.Bone, new Vector3(-2.9f, rowY, -0.02f), true);
                label.rectTransform.sizeDelta = new Vector2(1.8f, 0.5f);
                for (var f = 0; f < dice[d].Faces.Count; f++)
                {
                    var face = f;
                    var die = d;
                    var matches = targets.Where(t => t.DieIndex == die && (wholeDie || t.FaceIndex == face)).ToList();
                    var eligible = matches.Count > 0;
                    var local = new Vector3(-1.4f + f * 0.85f, rowY, 0f);
                    var plate = PanelModels.Create(targetRoot, $"Face{d}_{f}", new Vector2(0.72f, 0.6f), local + new Vector3(0f, 0f, 0.01f),
                        eligible ? ArtPalette.Rail : ArtPalette.Soot, 0.06f);
                    PrimitiveFactory.Text(targetRoot, "Value", BigNumberFormat.ToText(dice[d].Faces[f]), 2.2f,
                        eligible ? ArtPalette.Mustard : ArtPalette.BoneDim, local + new Vector3(0f, 0f, -0.03f), true);
                    if (eligible) targetHits[plate.AddComponent<BoxCollider>()] = matches[0];
                }
            }

            pendingProduct = product;
            yield return null;
        }

        private void UpdateTargetInput(Collider hit, bool clicked, bool cancel)
        {
            if (cancel)
            {
                Destroy(targetRoot.gameObject);
                targetRoot = null;
                targetHits.Clear();
                SetProductsVisible(true);
                return;
            }

            if (clicked && hit != null && targetHits.TryGetValue(hit, out var target))
                StartCoroutine(Busy(ApplyModification(target, hit.transform)));
        }

        private IEnumerator ApplyModification(EventModificationTarget target, Transform plate)
        {
            if (!run.TryChooseEventModification(pendingProduct, target.DieIndex, target.FaceIndex))
            {
                yield return Tween.Shake(plate, 0.05f, 0.3f);
                yield break;
            }

            // 개조 뒤 그 주사위의 면을 코어 값으로 다시 적어 보인다.
            var faces = run.Dice[target.DieIndex].Faces;
            var after = PrimitiveFactory.Text(targetRoot, "After",
                UiText.Format("event.mod.after", "{0}번 주사위: {1}", BigNumberFormat.ToText(target.DieIndex + 1),
                    string.Join(" / ", faces.Select(BigNumberFormat.ToText))), 2.4f, ArtPalette.Candle, new Vector3(0f, -2.1f, -0.03f), true);
            after.textWrappingMode = TextWrappingModes.NoWrap;
            yield return new WaitForSeconds(1.2f);
            yield return FadeOutAndFinish(0f);
        }

        // ───────────────────────── 공용 ─────────────────────────

        private IEnumerator FadeOutAndFinish(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            yield return Tween.Run(FadeSeconds, Ease.Linear, SetFade);
            finished = true;
            onDone?.Invoke();
        }

        private IEnumerator Busy(IEnumerator routine)
        {
            busy = true;
            yield return routine;
            busy = false;
        }

        private Collider Raycast(Vector2 screen)
        {
            var ray = cam.ScreenPointToRay(screen);
            return Physics.Raycast(ray, out var hit, 200f) ? hit.collider : null;
        }

        private void ClearStage(bool keepHealth = false)
        {
            for (var i = stageRoot.childCount - 1; i >= 0; i--)
            {
                var child = stageRoot.GetChild(i);
                if (keepHealth && healthMeter != null && child == healthMeter.transform) continue;
                Destroy(child.gameObject);
            }

            optionHits.Clear();
            optionCards.Clear();
            optionHomes.Clear();
            optionWarnings.Clear();
            productHits.Clear();
            targetHits.Clear();
            targetRoot = null;
            hoveredOption = -1;
            pendingFatalOption = -1;
            fatalRoot = null;
            fatalContinue = null;
            pendingProduct = -1;
            if (cardPanel != null) Destroy(cardPanel.gameObject);
            cardPanel = null;
        }

        private static void Line(Transform parent, string text, float size, Color color, ref float y, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            var line = PrimitiveFactory.Text(parent, "Line", text, size, color, new Vector3(0f, y, -0.02f), bold);
            line.textWrappingMode = TextWrappingModes.Normal;
            line.rectTransform.sizeDelta = new Vector2(OptionWidth - 0.3f, 0.7f);
            y -= size * 0.1f + 0.28f;
        }

        private void BuildTable()
        {
            var table = PrimitiveFactory.Empty(transform, "Table").transform;
            var cloth = ArtResolver.CreateSlot(table, ArtSlotKeys.TableCloth, catalog);
            cloth.transform.localScale = new Vector3(TableWidth, 1f, TableDepth);
            const float t = 0.45f;
            const float h = 0.35f;
            AddRail(table, new Vector3(0f, h * 0.5f - 0.02f, TableDepth * 0.5f + t * 0.5f), new Vector3(TableWidth + t * 2f, h, t));
            AddRail(table, new Vector3(0f, 0.04f, -TableDepth * 0.5f - t * 0.5f), new Vector3(TableWidth + t * 2f, 0.12f, t));
            AddRail(table, new Vector3(-TableWidth * 0.5f - t * 0.5f, h * 0.5f - 0.02f, 0f), new Vector3(t, h, TableDepth));
            AddRail(table, new Vector3(TableWidth * 0.5f + t * 0.5f, h * 0.5f - 0.02f, 0f), new Vector3(t, h, TableDepth));
        }

        private void AddRail(Transform parent, Vector3 position, Vector3 size)
        {
            var rail = ArtResolver.CreateSlot(parent, ArtSlotKeys.TableRail, catalog);
            rail.transform.localPosition = position;
            rail.transform.localScale = size;
        }

        private void BuildLights()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.12f, 0.11f);
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0f;

            var spot = new GameObject("Spotlight");
            spot.transform.SetParent(transform, false);
            spot.transform.position = new Vector3(0f, 11f, -3.5f);
            spot.transform.LookAt(new Vector3(0f, 0f, 0.6f));
            var light = spot.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color32(0xFF, 0xD9, 0xA8, 0xFF);
            light.intensity = 150f;
            light.range = 30f;
            light.spotAngle = 80f;
            light.innerSpotAngle = 45f;
            light.shadows = LightShadows.Soft;
        }

        private void BuildFade()
        {
            var quad = PrimitiveFactory.Quad(cam.transform, "Fade", new Vector2(4f, 3f),
                MaterialLibrary.Unlit(ArtPalette.Void, null, true), new Vector3(0f, 0f, cam.nearClipPlane + 0.05f));
            fadeRenderer = quad.GetComponent<Renderer>();
            SetFade(0f);
        }

        private void SetFade(float alpha)
        {
            fadeBlock ??= new MaterialPropertyBlock();
            if (fadeRenderer == null) return;
            Color color = ArtPalette.Void;
            color.a = alpha;
            fadeBlock.SetColor("_BaseColor", color);
            fadeBlock.SetColor("_Color", color);
            fadeRenderer.SetPropertyBlock(fadeBlock);
            fadeRenderer.enabled = alpha > 0.001f;
        }
    }
}
