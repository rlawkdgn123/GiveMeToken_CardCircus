using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Progression;
using Game.Presentation.Art;
using Game.Presentation.Battle;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using NodeKind = Game.Core.Progression.NodeKind; // Game.Presentation.Art에도 NodeKind가 있어 코어 쪽으로 고정(CS0104)

namespace Game.Presentation.Progression
{
    /// <summary>
    /// 챕터 선택·노드 선택 화면(ART_BIBLE §6.7.1, 기획 T85~T90): 한 장면의 두 단계. 같은 테이블에서 카메라만 0.6초 블렌드한다.
    /// 고를 수 있는 팩·진입 순서·보스 수치·카드 종류·뒤집을 장수는 전부 코어(RunProgression, N39) 값이고 화면은 정하지 않는다.
    /// 씬 ChapterNode.unity에 붙어 있고, 씬 흐름(GameFlow)이 Initialize를 부른다. onEnter는 노드·보스 진입 확정 또는
    /// 엘리트 공개 뒤 상점으로 넘어갈 때 페이드아웃이 끝나면 한 번 불리며, 다음 씬은 흐름이 RunPhase로 정한다.
    /// </summary>
    public sealed class ChapterNodeScreen : MonoBehaviour
    {
        private const float TableWidth = 18f;
        private const float TableDepth = 11f;
        private const float ChapterPitch = 60f;
        private const float NodePitch = 66f;
        private const float BlendSeconds = 0.45f;
        private const float FadeSeconds = 0.5f;
        private const float PaperY = 0.065f;
        private const float PackScale = 1.5f;
        private const float CardScale = 1.26f;
        private static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f);
        private static readonly Vector3 ChapterTarget = new Vector3(0f, 0f, 0.2f);
        private static readonly Vector3 NodeTarget = Vector3.zero;
        private static readonly Vector3 BossSpot = new Vector3(6.1f, PaperY, 2.45f);
        private static readonly Vector3 EliteSpot = new Vector3(6.1f, PaperY, 0.4f);
        private static readonly Vector3 PanelSpot = new Vector3(4.45f, 0.90f, 0.35f);
        private const float PanelPitch = 77f;
        private const float PanelWidth = 4.4f;

        // 좁은 화면에서도 오른쪽 보스 안내와 진입 버튼을 자르지 않는다.
        private float CameraDistance => Mathf.Max(14.2f, 23.7f / Mathf.Max(0.5f, cam.aspect));

        [SerializeField] private ArtSlotCatalog catalog;
        [SerializeField] private Camera targetCamera;

        private Camera cam;
        private RunProgression run;
        private Action onEnter;
        private bool busy;

        private Transform stageRoot;
        private Renderer fadeRenderer;
        private MaterialPropertyBlock fadeBlock;

        // 챕터 선택
        private readonly List<CardPackView> packs = new List<CardPackView>();
        private readonly Dictionary<CardPackView, int> packChapter = new Dictionary<CardPackView, int>();
        private readonly HashSet<CardPackView> openPacks = new HashSet<CardPackView>();
        private CardPackView openedPack;
        private readonly List<NodeCardView> packCards = new List<NodeCardView>();
        private Transform panel;
        private Collider confirmButton;
        private Collider backButton;
        private CardPackView hoveredPack;

        // 노드 선택
        private readonly Dictionary<int, NodeCardView> nodeViews = new Dictionary<int, NodeCardView>();
        private readonly Dictionary<NodeCardView, int> nodeIds = new Dictionary<NodeCardView, int>();
        private NodeCardView asideBoss;
        private NodeCardView asideElite;
        private NodeCardView hoveredNode;
        private NodeCardView chosenNode;
        private Vector3 chosenHome;
        private Transform enterSign;
        private Collider enterButton;
        private HealthMeterView healthMeter;
        private TextMeshPro flipHint;

        private void Awake()
        {
            MaterialLibrary.Configure(catalog);
            BattleTableArt.RegisterAll();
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
            CameraPose.Orbit(ChapterTarget, CameraDistance, ChapterPitch).ApplyTo(cam);

            BuildTable();
            BuildLights();
            BuildFade();
            stageRoot = PrimitiveFactory.Empty(transform, "Stage").transform;
        }

        /// <summary>런 상태에 맞는 단계로 화면을 연다. onEnterNode는 진입(또는 상점 이동)이 확정돼 페이드아웃이 끝난 뒤 한 번 불린다.</summary>
        public void Initialize(RunProgression progression, Action onEnterNode)
        {
            run = progression ?? throw new ArgumentNullException(nameof(progression));
            onEnter = onEnterNode;
            StopAllCoroutines();
            busy = false;
            ClearStage();
            // 방어 처리: 흐름은 보스 차례에만 이 씬을 BattleReady로 연다. 보스가 아니면 화면을 꾸미지 않고 바로 나간다.
            if (run.Phase == RunPhase.BattleReady && !run.IsBossNext)
            {
                StartCoroutine(Busy(LeaveScreen()));
                return;
            }

            // 씬 로드 직후 0.5초 Void 페이드인(로드 전 페이드아웃은 LeaveScreen이 끝낸 뒤 콜백). 연출과 같이 돌아 입력 잠금과는 무관.
            SetFade(1f);
            StartCoroutine(Tween.Run(FadeSeconds, Ease.Linear, t => SetFade(1f - t)));

            switch (run.Phase)
            {
                case RunPhase.ChapterSelect:
                    CameraPose.Orbit(ChapterTarget, CameraDistance, ChapterPitch).ApplyTo(cam);
                    BuildChapterStage();
                    break;
                case RunPhase.NodePreview:
                case RunPhase.NodeSelect:
                case RunPhase.ElitePreview:
                case RunPhase.BattleReady:
                    CameraPose.Orbit(NodeTarget, CameraDistance, NodePitch).ApplyTo(cam);
                    StartCoroutine(Busy(NodeStage(false)));
                    break;
                default:
                    throw new InvalidOperationException($"Chapter/node screen cannot show phase {run.Phase}.");
            }
        }

        private void Update()
        {
            if (Game.Presentation.SettingsOverlay.Blocked) return;
            if (run == null || busy) return;
            var mouse = Mouse.current;
            if (mouse == null) return;

            var hit = Raycast(mouse.position.ReadValue());
            var clicked = mouse.leftButton.wasPressedThisFrame;
            var cancel = mouse.rightButton.wasPressedThisFrame;

            if (panel != null)
            {
                if (clicked && hit == confirmButton) StartCoroutine(Busy(ConfirmChapter()));
                else if ((clicked && hit == backButton) || cancel) StartCoroutine(Busy(ClosePack()));
                else UpdatePackInput(hit, clicked);
                return;
            }

            if (enterSign != null)
            {
                if (clicked && hit == enterButton) StartCoroutine(Busy(EnterNode()));
                else if (cancel && chosenNode != null && chosenNode != asideBoss) StartCoroutine(Busy(CancelChoice()));
                return;
            }

            if (packs.Count > 0) UpdatePackInput(hit, clicked);
            else UpdateNodeInput(hit, clicked);
        }

        // ───────────────────────── 챕터 선택 ─────────────────────────

        private void BuildChapterStage()
        {
            // 남은 팩만 놓는다(깬 팩은 빠짐, T85). 순서 자유(N39): 남은 팩은 모두 고를 수 있고, 몇 번째 진입인지는 모든 팩이 같다.
            var chapters = run.AvailableChapters;
            var order = run.NextChapterOrder;
            for (var i = 0; i < chapters.Count; i++)
            {
                var chapter = chapters[i];
                var pack = CardPackView.Create(stageRoot, catalog, chapter);
                pack.transform.SetPositionAndRotation(PackHome(i, chapters.Count), Flat);
                pack.transform.localScale = Vector3.one * PackScale;
                pack.SetState(PackState.Available);
                openPacks.Add(pack);
                packs.Add(pack);
                packChapter[pack] = chapter;

                var plate = PrimitiveFactory.Text(stageRoot, $"Order{chapter}",
                    UiText.Format("chapter.order", "{0}번째 챕터", BigNumberFormat.ToText(order)), 2.2f, ArtPalette.Mustard,
                    PlateHome(i, chapters.Count), true);
                plate.transform.rotation = Flat;
                PanelModels.Create(plate.transform, "OrderPlate", new Vector2(1.6f, 0.36f), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.06f);
            }
        }

        private static Vector3 PackHome(int index, int count)
        {
            var x = (index - (count - 1) * 0.5f) * 2.55f;
            return new Vector3(x, 0.32f, 0.12f);
        }

        private static Vector3 PlateHome(int index, int count) =>
            PackHome(index, count) + new Vector3(0f, -0.23f, -1.68f);

        private void UpdatePackInput(Collider hit, bool clicked)
        {
            var pack = hit != null ? hit.GetComponentInParent<CardPackView>() : null;
            if (pack == openedPack || !openPacks.Contains(pack)) pack = null;
            if (hoveredPack != null && hoveredPack != pack) hoveredPack.SetHover(false);
            hoveredPack = pack;
            if (pack == null) return;
            pack.SetHover(true);
            if (clicked) StartCoroutine(Busy(OpenPack(pack)));
        }

        private IEnumerator OpenPack(CardPackView pack)
        {
            bool switching = openedPack != null;
            if (switching)
            {
                StartCoroutine(openedPack.CloseLid(0.18f));
                foreach (var card in packCards) Destroy(card.gameObject);
                packCards.Clear();
                Destroy(panel.gameObject);
                panel = null;
            }
            openedPack = pack;
            pack.SetHover(false);
            hoveredPack = null;
            for (var i = 0; i < packs.Count; i++)
            {
                var item = packs[i];
                var offset = new Vector3(-2.30f, 0f, item == pack ? -0.93f : -0.55f);
                StartCoroutine(Tween.Move(item.transform, PackHome(i, packs.Count) + offset, 0.25f, Ease.OutCubic));
                var plate = stageRoot.Find($"Order{packChapter[item]}");
                if (plate != null) StartCoroutine(Tween.Move(plate, PlateHome(i, packs.Count) + offset, 0.25f, Ease.OutCubic));
            }
            yield return pack.OpenLid(0.25f);
            var faces = Enumerable.Repeat(NodeCardFace.GeneralBattle, ChapterNodes.GeneralBattleCount)
                .Concat(Enumerable.Repeat(NodeCardFace.Event, ChapterNodes.EventCount))
                .Append(NodeCardFace.Elite).Append(NodeCardFace.Boss).ToList();
            // 미리보기는 팩 위 한 줄로 펼쳐 다른 팩이나 이름표를 덮지 않는다.
            for (var i = 0; i < faces.Count; i++)
            {
                var card = MakeNode($"PackCard{i}", pack.CardSpawnPoint);
                card.transform.localScale = Vector3.one * 0.84f;
                card.ShowFaceImmediate(faces[i]);
                packCards.Add(card);
                var target = new Vector3(-2.3f + (i - (faces.Count - 1) * 0.5f) * 0.87f, PaperY, 2.32f);
                StartCoroutine(Tween.Move(card.transform, target, 0.22f, Ease.OutCubic));
                if (!switching) yield return new WaitForSeconds(0.024f);
            }
            yield return SlideInPanel(packChapter[pack], faces);
        }

        /// <summary>
        /// 보스 설명 패널(T89): 「n번째 챕터」 / 보스 이름 / 전환 설명(문자열 표) / 이번 진입 순서의 보스 수치(PreviewBoss 행 그대로:
        /// 인력, 공격 주사위 수·눈, 카운트) / 노드 덱 구성.
        /// </summary>
        private IEnumerator SlideInPanel(int chapter, IReadOnlyList<NodeCardFace> faces)
        {
            var boss = run.PreviewBoss(chapter);
            panel = PrimitiveFactory.Empty(stageRoot, "BossPanel").transform;
            panel.rotation = Quaternion.Euler(PanelPitch, 0f, 0f);
            panel.position = PanelSpot + new Vector3(6f, 0f, 0f);
            const float w = PanelWidth;
            // 덱 행(4종 노드 구성 + 면 두 줄)까지 들어가는 높이. 줄 간격을 좁혀(0.2→0.1) 6.0 → 4.8로 줄여 테이블 천 아래로 가라앉지 않고 화면 안에 든다.
            const float h = 4.8f;
            PanelModels.Create(panel, "Board", new Vector2(w, h + 0.54f), new Vector3(0f, 0.04f, 0.02f), ArtPalette.Soot, 0.1f);

            var y = h * 0.5f - 0.3f;
            Line(panel, UiText.Get("chapter.bossDesc", "보스 설명"), 2.2f, ArtPalette.Mustard, ref y, true);
            Line(panel, UiText.Format("chapter.order", "{0}번째 챕터", BigNumberFormat.ToText(run.NextChapterOrder)), 2.0f,
                ArtPalette.Bone, ref y);
            var bossKey = $"enemy.{boss.NameId}";
            Line(panel, UiText.Get(bossKey + ".name", UiText.Get("battle.enemy.unnamed", "(이름 미정)")), 2.8f, ArtPalette.Bone, ref y, true);
            Line(panel, UiText.Get(bossKey + ".desc", string.Empty), 1.7f, ArtPalette.BoneDim, ref y);

            // 이번 진입 순서의 보스 실제 수치(표 값 그대로). 문구는 전투 정보 간판과 같은 키를 쓴다.
            Line(panel, UiText.Format("chapter.boss.manpower", "인력 {0}", BigNumberFormat.ToText(boss.Manpower)), 1.9f, ArtPalette.Bone, ref y);
            if (boss.Deck != null)
            {
                // 적 덱 행: 공격 주사위 필드는 쓰지 않는다(옛 행의 휴면값). 주사위 1~4번 각자의 면은 덱 정의 그대로,
                // 전투 정보 간판(EnemyInfoBoardView.SetDeckFaces)과 같은 두 줄(1·2번 / 3·4번)·같은 키로 적는다.
                DeckFaceLines(panel, boss.Deck.DiceFaces, ref y);

                // 전투 시작 카운트 = 리필 패턴의 첫 값, 다음 값 = 둘째 값(코어 EnemyRefillPattern.ValueAt). 리필이 고정이면 「다음」은 붙이지 않는다.
                var refill = boss.Deck.Refill;
                var start = BigNumberFormat.ToText(refill.ValueAt(0));
                Line(panel, boss.Deck.RefillShape == EnemyRefillShape.Fixed
                    ? UiText.Format("battle.enemy.count", "행동까지 {0}장", start)
                    : UiText.Format("battle.enemy.countNext", "행동까지 {0}장 · 다음 {1}", start, BigNumberFormat.ToText(refill.ValueAt(1))),
                    1.9f, ArtPalette.Bone, ref y);
            }
            else
            {
                Line(panel, UiText.Format("battle.enemy.attack", "공격 주사위 {0}개 · 눈 {1}", BigNumberFormat.ToText(boss.AttackDiceCount),
                    string.Join("/", boss.AttackFaces.Select(face => BigNumberFormat.ToText(face)))), 1.9f, ArtPalette.Bone, ref y);
                Line(panel, UiText.Format("battle.enemy.count", "행동까지 {0}장", BigNumberFormat.ToText(boss.CardsPerAction)), 1.9f,
                    ArtPalette.Bone, ref y);
            }

            y -= 0.1f;
            foreach (var group in faces.GroupBy(face => face))
                KindLine(panel, group.Key, group.Count(), ref y);

            confirmButton = Button(panel, "Confirm", UiText.Get("chapter.confirm", "이 챕터로"), ArtPalette.Mustard,
                new Vector3(-w * 0.25f, -h * 0.5f + 0.45f, 0f));
            backButton = Button(panel, "Back", UiText.Get("chapter.back", "다른 팩"), ArtPalette.Bone,
                new Vector3(w * 0.25f, -h * 0.5f + 0.45f, 0f));
            yield return Tween.Move(panel, PanelSpot, 0.35f, Ease.OutCubic);
        }

        private IEnumerator ConfirmChapter()
        {
            var chapter = packChapter[openedPack];
            var spawn = openedPack.CardSpawnPoint;
            foreach (var card in packCards) StartCoroutine(Tween.Move(card.transform, spawn, 0.3f, Ease.OutCubic));
            yield return Tween.Move(panel, panel.position + new Vector3(6f, 0f, 0f), 0.3f, Ease.OutCubic);
            yield return openedPack.CloseLid();

            run.SelectChapter(chapter); // 코어가 막으면 예외(화면은 코어가 준 남은 팩만 놓는다)
            yield return CameraPose.BlendTo(cam, CameraPose.Orbit(NodeTarget, CameraDistance, NodePitch), BlendSeconds);
            ClearStage();
            yield return NodeStage(true);
        }

        private IEnumerator ClosePack()
        {
            var spawn = openedPack.CardSpawnPoint;
            foreach (var card in packCards) StartCoroutine(Tween.Move(card.transform, spawn, 0.3f, Ease.OutCubic));
            StartCoroutine(Tween.Move(panel, panel.position + new Vector3(6f, 0f, 0f), 0.3f, Ease.OutCubic));
            yield return new WaitForSeconds(0.3f);
            foreach (var card in packCards) Destroy(card.gameObject);
            packCards.Clear();
            Destroy(panel.gameObject);
            panel = null;
            yield return openedPack.CloseLid();
            for (var i = 0; i < packs.Count; i++)
            {
                StartCoroutine(Tween.Move(packs[i].transform, PackHome(i, packs.Count), 0.3f, Ease.OutCubic));
                var plate = stageRoot.Find($"Order{packChapter[packs[i]]}");
                if (plate != null) StartCoroutine(Tween.Move(plate, PlateHome(i, packs.Count), 0.3f, Ease.OutCubic));
            }
            yield return new WaitForSeconds(0.3f);
            openedPack = null;
        }

        // ───────────────────────── 노드 선택 ─────────────────────────

        private IEnumerator NodeStage(bool intro)
        {
            healthMeter = HealthMeterView.Create(stageRoot, catalog, new Vector3(-5.4f, 0.65f, -3.35f), NodePitch);
            healthMeter.Show(run.Health);
            BuildHistory();

            if (run.Phase == RunPhase.NodePreview)
            {
                // 공개된 팩 구성은 이미 확인했다. 코어가 섞은 뒷면과 별도 두 장을 한 줄로 나눈다.
                run.ConfirmNodePreview();
                var nodes = run.AvailableNodes;
                var dealt = new List<NodeCardView>();
                foreach (var node in nodes)
                {
                    var card = MakeNode($"Node{node.Id}", DealOrigin);
                    nodeViews[node.Id] = card;
                    nodeIds[card] = node.Id;
                    card.ShowBack();
                    dealt.Add(card);
                }
                asideElite = MakeNode("AsideElite", DealOrigin);
                asideBoss = MakeNode("AsideBoss", DealOrigin);
                asideElite.ShowFaceImmediate(NodeCardFace.Elite);
                asideBoss.ShowFaceImmediate(NodeCardFace.Boss);
                dealt.Add(asideElite);
                dealt.Add(asideBoss);
                yield return Deal(dealt);
                StartCoroutine(Tween.Move(asideBoss.transform, BossSpot, 0.36f, Ease.InOutCubic));
                yield return Tween.Move(asideElite.transform, EliteSpot, 0.36f, Ease.InOutCubic);
                for (int i = 0; i < nodes.Count; i++)
                    StartCoroutine(Tween.Move(dealt[i].transform, FanSpot(i, nodes.Count), 0.26f, Ease.InOutCubic));
                yield return new WaitForSeconds(0.27f);
                ShowHint();
                yield break;
            }

            asideBoss = MakeNode("AsideBoss", BossSpot);
            asideBoss.ShowFaceImmediate(NodeCardFace.Boss);
            asideElite = MakeNode("AsideElite", EliteSpot);
            asideElite.ShowFaceImmediate(NodeCardFace.Elite);
            asideElite.gameObject.SetActive(EliteStillAside());
            if (run.IsElitePreviewPending)
            {
                // T88: 엘리트 카드가 가운데로 내려와 1초 보이고 엎어져 뒷면 줄에 섞인다(코어가 뒷면 번호를 새로 매김).
                yield return Tween.Move(asideElite.transform, new Vector3(0f, PaperY, 1.25f), 0.4f, Ease.OutCubic);
                yield return new WaitForSeconds(1f);
                yield return FlipDown(asideElite, 0.3f);
                yield return Tween.Move(asideElite.transform, DealOrigin, 0.3f, Ease.OutCubic);
                asideElite.gameObject.SetActive(false);
                run.ConfirmNodePreview();

                // 엘리트 공개가 상점 앞에서 열렸으면 코어가 상점 단계로 간다 → 흐름이 상점 씬을 연다.
                if (run.Phase == RunPhase.Shop)
                {
                    yield return LeaveScreen();
                    yield break;
                }

                intro = true;
            }

            if (run.IsBossNext)
            {
                // 보스 차례: 오른쪽 위 보스 카드가 가운데로 내려와 확대 + 진입 확인
                chosenNode = asideBoss;
                chosenHome = asideBoss.transform.position;
                yield return Present(asideBoss);
                yield break;
            }

            yield return LayoutAvailable(intro);
        }

        /// <summary>엘리트가 아직 오른쪽 위에 따로 있는가: 일반 전투 3번(T88) 전에는 덱 밖, 공개 단계에서는 가운데로 내려올 차례.</summary>
        private bool EliteStillAside() =>
            run.Phase == RunPhase.NodePreview || run.IsElitePreviewPending ||
            (run.Phase == RunPhase.NodeSelect && run.CompletedGeneralBattles < ChapterNodes.EliteAfterGeneralBattles);

        /// <summary>코어의 남은 노드를 펼친다: 앞면 카드는 앞면, 나머지는 뒷면. 뒤집기는 플레이어가 한다(T87, FlipNode).</summary>
        private IEnumerator LayoutAvailable(bool animate)
        {
            var nodes = run.AvailableNodes;
            for (var i = 0; i < nodes.Count; i++)
            {
                var view = MakeNode($"Node{nodes[i].Id}", animate ? DealOrigin : FanSpot(i, nodes.Count));
                if (nodes[i].Kind.HasValue) view.ShowFaceImmediate(ToFace(nodes[i].Kind.Value));
                else view.ShowBack();
                nodeViews[nodes[i].Id] = view;
                nodeIds[view] = nodes[i].Id;
                if (animate)
                {
                    StartCoroutine(Tween.Move(view.transform, FanSpot(i, nodes.Count), 0.3f, Ease.OutCubic));
                    yield return new WaitForSeconds(0.05f);
                }
            }

            if (animate) yield return new WaitForSeconds(0.3f);

            ShowHint();
        }

        private void ShowHint()
        {
            flipHint = PrimitiveFactory.Text(stageRoot, "FlipHint", string.Empty, 2.2f, ArtPalette.Mustard,
                new Vector3(0f, 0.11f, -0.27f), true);
            flipHint.transform.rotation = Flat;
            RefreshNodeState();
        }

        /// <summary>뒤집을 장수(코어 PendingNodeFlips)에 맞춰 뒷면 카드 어둡게·안내 줄을 갱신한다.</summary>
        private void RefreshNodeState()
        {
            var pending = run.PendingNodeFlips;
            foreach (var view in nodeViews.Values)
                view.SetDim(!view.IsFaceUp && pending == 0);
            if (flipHint != null)
                flipHint.text = pending > 0
                    ? UiText.Format("node.flipHint", "뒷면 카드를 {0}장 뒤집으세요", BigNumberFormat.ToText(pending))
                    : "앞면 카드 중 한 장을 선택하세요";
        }

        private void UpdateNodeInput(Collider hit, bool clicked)
        {
            var view = hit != null ? hit.GetComponentInParent<NodeCardView>() : null;
            var pending = run.PendingNodeFlips;
            // 뒤집을 장수가 남았으면 뒷면 카드만, 다 채웠으면 앞면 카드만 누를 수 있다(뒷면 직접 진입 없음).
            var selectable = view != null && nodeIds.ContainsKey(view) && (pending > 0 ? !view.IsFaceUp : view.IsFaceUp);
            if (hoveredNode != null && (!selectable || hoveredNode != view)) Lift(hoveredNode, false);
            hoveredNode = selectable ? view : null;
            if (hoveredNode != null) Lift(hoveredNode, true);
            if (!clicked || hoveredNode == null) return;

            var target = hoveredNode;
            hoveredNode = null;
            if (!target.IsFaceUp)
            {
                StartCoroutine(Busy(FlipNode(target)));
                return;
            }

            chosenNode = target;
            chosenHome = FanSpot(IndexOf(chosenNode), nodeViews.Count);
            StartCoroutine(Busy(Present(chosenNode)));
        }

        /// <summary>뒤집기(§6.7.1): 0.08 들림 → 코어 FlipNode가 준 종류로 Y축 뒤집기 0.3초 → 테두리 빛 한 번(0.2초).</summary>
        private IEnumerator FlipNode(NodeCardView view)
        {
            var kind = run.FlipNode(nodeIds[view]);
            var home = FanSpot(IndexOf(view), nodeViews.Count);
            view.transform.position = home + new Vector3(0f, 0.08f, 0f);
            yield return view.Flip(ToFace(kind));
            view.SetHighlight(true);
            yield return new WaitForSeconds(0.2f);
            view.SetHighlight(false);
            view.transform.position = home;
            RefreshNodeState();
        }

        private void Lift(NodeCardView view, bool on)
        {
            view.SetHighlight(on);
            var home = FanSpot(IndexOf(view), nodeViews.Count);
            var rise = 0.19f + 0.035f * Mathf.Sin(7f * Time.time);
            view.transform.position = on ? Vector3.Lerp(view.transform.position, home + Vector3.up * rise,
                1f - Mathf.Exp(-22f * Time.deltaTime)) : home;
        }

        private int IndexOf(NodeCardView view) => nodeViews.Values.ToList().IndexOf(view);

        /// <summary>고른 카드를 가운데로 확대해서 옮기고, 테이블 위 별도 위치에 진입 간판을 띄운다.</summary>
        private IEnumerator Present(NodeCardView view)
        {
            view.SetHighlight(true);
            if (flipHint != null) flipHint.gameObject.SetActive(false);
            var center = new Vector3(0f, 0.14f, -0.89f);
            StartCoroutine(Tween.Scale(view.transform, Vector3.one * 1.55f, 0.3f, Ease.OutCubic));
            yield return Tween.Move(view.transform, center, 0.3f, Ease.OutCubic);

            enterSign = PrimitiveFactory.Empty(stageRoot, "EnterSign").transform;
            enterSign.SetPositionAndRotation(new Vector3(0f, 0.24f, -2.28f), Quaternion.Euler(NodePitch, 0f, 0f));
            enterSign.localScale = Vector3.one * 1.28f;
            enterButton = Button(enterSign, "Enter", UiText.Get("node.enter", "들어가기"), ArtPalette.Mustard, Vector3.zero);
        }

        private IEnumerator CancelChoice()
        {
            Destroy(enterSign.gameObject);
            enterSign = null;
            chosenNode.SetHighlight(false);
            StartCoroutine(Tween.Scale(chosenNode.transform, Vector3.one * CardScale, 0.3f, Ease.OutCubic));
            yield return Tween.Move(chosenNode.transform, chosenHome, 0.3f, Ease.OutCubic);
            chosenNode = null;
            if (flipHint != null) flipHint.gameObject.SetActive(true);
        }

        /// <summary>진입 확정: 코어 SelectNode(앞면 카드만, 보스는 이미 BattleReady) → 페이드아웃 → 콜백.</summary>
        private IEnumerator EnterNode()
        {
            if (chosenNode != asideBoss) run.SelectNode(nodeIds[chosenNode]);
            yield return LeaveScreen();
        }

        /// <summary>0.5초 Void 페이드아웃 뒤 콜백 한 번. 다음 씬은 흐름이 지금 RunPhase로 정한다.</summary>
        private IEnumerator LeaveScreen()
        {
            yield return Tween.Run(FadeSeconds, Ease.Linear, SetFade);
            onEnter?.Invoke();
        }

        private void BuildHistory()
        {
            var used = run.UsedNodes;
            for (var i = 0; i < used.Count; i++)
            {
                if (!used[i].Kind.HasValue) continue;
                var card = MakeNode($"Used{used[i].Id}", new Vector3((i - (used.Count - 1) * 0.5f) * 0.86f, PaperY, -3.40f));
                card.transform.localScale = Vector3.one * 0.76f; // 진행 내역은 테이블에 앞면으로 눕힌다
                card.ShowFaceImmediate(ToFace(used[i].Kind.Value));
            }
        }

        private static readonly Vector3 DealOrigin = new Vector3(-5.5f, 0.54f, -2.15f);

        private static Vector3 FanSpot(int index, int count) =>
            new Vector3((index - (count - 1) * 0.5f) * 1.39f - 0.28f, PaperY, 1.35f);

        private IEnumerator Deal(List<NodeCardView> deck)
        {
            const float stagger = 0.052f;
            const float slide = 0.30f;
            float duration = slide + (deck.Count - 1) * stagger;
            yield return Tween.Run(duration, Ease.Linear, tick =>
            {
                for (int i = 0; i < deck.Count; i++)
                {
                    var progress = Mathf.Clamp01((tick * duration - i * stagger) / slide);
                    var start = DealOrigin + Vector3.up * (0.038f * (deck.Count - i));
                    var end = new Vector3((i - (deck.Count - 1) * 0.5f) * 1.25f, PaperY, 1.35f);
                    var tr = deck[i].transform;
                    tr.position = Vector3.Lerp(start, end, Ease.OutCubic(progress))
                        + Vector3.up * (0.24f * Mathf.Sin(progress * Mathf.PI));
                    tr.rotation = Flat * Quaternion.AngleAxis((1f - progress) * -13f, Vector3.forward);
                }
            });
        }

        private NodeCardView MakeNode(string name, Vector3 position)
        {
            var card = NodeCardView.Create(stageRoot, catalog, name);
            card.transform.SetPositionAndRotation(position, Flat);
            card.transform.localScale = Vector3.one * CardScale;
            return card;
        }

        private static NodeCardFace ToFace(NodeKind kind) => kind switch
        {
            NodeKind.Event => NodeCardFace.Event,
            NodeKind.Elite => NodeCardFace.Elite,
            _ => NodeCardFace.GeneralBattle
        };

        /// <summary>앞면 카드를 엎는다: 카드 루트가 옆으로 90° 돌아 옆면이 될 때 뒷면으로 바꾸고 되돌아온다(NodeCardView에 엎기 연출이 없어 화면이 만든다).</summary>
        private static IEnumerator FlipDown(NodeCardView view, float duration)
        {
            var home = view.transform.position;
            var rotation = view.transform.rotation;
            yield return Tween.Run(duration, Ease.InOutCubic, t =>
            {
                if (t >= 0.5f && view.IsFaceUp) view.ShowBack();
                view.transform.position = home + Vector3.up * (0.65f * Mathf.Sin(Mathf.PI * t));
                view.transform.rotation = rotation * Quaternion.Euler(0f, 180f * (t < 0.5f ? t : t - 1f), 0f);
            });
        }

        // ───────────────────────── 공용 ─────────────────────────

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

        private void ClearStage()
        {
            for (var i = stageRoot.childCount - 1; i >= 0; i--) Destroy(stageRoot.GetChild(i).gameObject);
            packs.Clear();
            packChapter.Clear();
            openPacks.Clear();
            packCards.Clear();
            nodeViews.Clear();
            nodeIds.Clear();
            openedPack = null;
            panel = null;
            enterSign = null;
            chosenNode = null;
            hoveredNode = null;
            hoveredPack = null;
            flipHint = null;
        }

        private const float LinePadding = 0.1f; // 줄 간격 = 글자 크기 × 0.1 + 이 값(보스 패널 줄·면 줄 공통)

        private static void Line(Transform parent, string text, float size, Color color, ref float y, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            var line = PrimitiveFactory.Text(parent, "Line", text, size, color, new Vector3(0f, y, -0.02f), bold);
            line.textWrappingMode = TextWrappingModes.Normal;
            line.rectTransform.sizeDelta = new Vector2(4.0f, 0.6f);
            y -= size * 0.1f + LinePadding;
        }

        /// <summary>
        /// 적 덱 행의 주사위 면. 같은 면끼리 묶어 최대 두 줄(<see cref="DeckFacesText"/>, battle.enemy.dieFaces, 값은 덱 정의 그대로).
        /// 한 줄에 다 들어가지 않으면 줄바꿈하지 않고 글자를 줄여 맞춘다(주사위마다 면이 달라도 줄 수가 늘지 않는다).
        /// </summary>
        private static void DeckFaceLines(Transform parent, IReadOnlyList<IReadOnlyList<int>> diceFaces, ref float y)
        {
            const float size = 1.7f;
            const float width = 4.0f;
            foreach (var line in DeckFacesText.Lines(diceFaces))
            {
                var text = PrimitiveFactory.Text(parent, "DieFaces", line, size, ArtPalette.Bone,
                    new Vector3(0f, y, -0.02f), false);
                text.rectTransform.sizeDelta = new Vector2(width, 0.6f);
                text.ForceMeshUpdate();
                if (text.preferredWidth > width)
                {
                    text.fontSize = size * width / text.preferredWidth;
                    text.ForceMeshUpdate();
                }

                y -= size * 0.1f + LinePadding;
            }
        }

        /// <summary>노드 구성 한 줄: 종류 색 작은 카드 도형 + 종류 글자(어두운 판에서 읽히게 글자는 Bone) + 장수(§6.2 색 + 글자).</summary>
        private static void KindLine(Transform parent, NodeCardFace face, int count, ref float y)
        {
            var color = KindColor(face);
            PrimitiveFactory.Quad(parent, "KindChip", new Vector2(0.22f, 0.31f), MaterialLibrary.Unlit(color), new Vector3(-1.6f, y, -0.02f));
            var label = PrimitiveFactory.Text(parent, "Kind", KindText(face), 1.9f, ArtPalette.Bone, new Vector3(-1.35f, y, -0.02f), true,
                TextAlignmentOptions.Left);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            PrimitiveFactory.Text(parent, "Count", "× " + BigNumberFormat.ToText(count), 1.9f, ArtPalette.Bone, new Vector3(1.4f, y, -0.02f), true);
            y -= 0.32f;
        }

        private static Color32 KindColor(NodeCardFace face) => face switch
        {
            NodeCardFace.Event => ArtPalette.Teal,
            NodeCardFace.Elite => ArtPalette.Stripe,
            NodeCardFace.Boss => ArtPalette.Blood,
            _ => ArtPalette.Mustard
        };

        private static string KindText(NodeCardFace face) => face switch
        {
            NodeCardFace.Event => UiText.Get("node.kind.event", "이벤트"),
            NodeCardFace.Elite => UiText.Get("node.kind.elite", "엘리트"),
            NodeCardFace.Boss => UiText.Get("node.kind.boss", "보스"),
            _ => UiText.Get("node.kind.general", "일반 전투")
        };

        private static Collider Button(Transform parent, string name, string text, Color32 color, Vector3 localPosition)
        {
            var board = PanelModels.Create(parent, name, new Vector2(1.7f, 0.5f), localPosition + new Vector3(0f, 0f, 0.01f), ArtPalette.Rail, 0.08f);
            PrimitiveFactory.Text(parent, name + "Label", text, 2.2f, color, localPosition + new Vector3(0f, 0f, -0.03f), true);
            return board.AddComponent<BoxCollider>(); // 간판 루트 localScale이 크기라 단위 상자가 간판을 덮는다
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

        /// <summary>페이드아웃용 Void 덮개(화면 어둠 덮개는 §5 3D 규칙의 예외). 카메라 바로 앞에 붙인다.</summary>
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
