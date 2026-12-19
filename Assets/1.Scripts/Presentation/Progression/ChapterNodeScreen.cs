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
        private const float CameraDistance = 15f;
        private const float BlendSeconds = 0.6f;
        private const float FadeSeconds = 0.5f;

        private static readonly Vector3 ChapterTarget = new Vector3(0f, 0f, 0.2f);
        private static readonly Vector3 NodeTarget = new Vector3(0f, 0f, 0.9f);
        private static readonly Vector3 AsideSpot = new Vector3(6.4f, 0f, 3.2f);
        // 보스 설명 패널 자리·기울기(N40 캡처 재작업): 1280x720 계산값 — 카메라 pitch 30·FOV 35·거리 15(ChapterTarget 기준) 투영,
        // 간판 4.4x4.8 · 중심 (4.9, 1.75, 1.3) · 뒤로 50° 기울임. 화면 위 끝 NDC 0.86(위에서 6.9%), 아래 끝 −0.04(위에서 52%),
        // 가로 NDC 0.30~0.89(왼쪽 65%~오른쪽 94.4%), 아래 끝 월드 높이 0.21(테이블 천 아래로 가라앉지 않음). 720p·1080p는 비율이 같아 같은 값.
        private static readonly Vector3 PanelSpot = new Vector3(4.9f, 1.75f, 1.3f);
        private const float PanelPitch = 50f;
        private const float PanelWidth = 4.4f;
        // v2: 열린 팩의 부채꼴(맨 오른쪽 카드 +35°)이 보스 패널 왼쪽 글자를 가리지 않게, 열리는 팩이 비켜 서는 오른쪽 한계(팩 중심 X).
        // 부채꼴 오른쪽 끝 = 팩 X + 팩 높이×0.95×sin35 + 카드 반폭×cos35 + 카드 반높이×sin35 (≈ +1.62). 패널 왼쪽 변 X(2.7)에서 0.38 띄운다.
        private const float PanelFanClearance = 0.38f;
        private static float FanReach => CardPackView.Height * 0.95f * Mathf.Sin(35f * Mathf.Deg2Rad)
            + NodeCardView.Width * 0.5f * Mathf.Cos(35f * Mathf.Deg2Rad) + NodeCardView.Height * 0.5f * Mathf.Sin(35f * Mathf.Deg2Rad);
        private static float OpenedPackMaxX => PanelSpot.x - PanelWidth * 0.5f - PanelFanClearance - FanReach;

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
            CameraPose.Orbit(ChapterTarget, CameraDistance, CameraPose.SelectPitch).ApplyTo(cam);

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
                    CameraPose.Orbit(ChapterTarget, CameraDistance, CameraPose.SelectPitch).ApplyTo(cam);
                    BuildChapterStage();
                    break;
                case RunPhase.NodePreview:
                case RunPhase.NodeSelect:
                case RunPhase.ElitePreview:
                case RunPhase.BattleReady:
                    CameraPose.Orbit(NodeTarget, CameraDistance, CameraPose.SelectPitch).ApplyTo(cam);
                    StartCoroutine(Busy(NodeStage(false)));
                    break;
                default:
                    throw new InvalidOperationException($"Chapter/node screen cannot show phase {run.Phase}.");
            }
        }

        private void Update()
        {
            if (run == null || busy) return;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null) return;

            var hit = Raycast(mouse.position.ReadValue());
            var clicked = mouse.leftButton.wasPressedThisFrame;
            var cancel = mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);

            if (panel != null)
            {
                if (clicked && hit == confirmButton) StartCoroutine(Busy(ConfirmChapter()));
                else if ((clicked && hit == backButton) || cancel) StartCoroutine(Busy(ClosePack()));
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
                pack.transform.SetPositionAndRotation(PackHome(i, chapters.Count), PackTilt());
                pack.SetState(PackState.Available);
                openPacks.Add(pack);
                packs.Add(pack);
                packChapter[pack] = chapter;

                var plate = PrimitiveFactory.Text(stageRoot, $"Order{chapter}",
                    UiText.Format("chapter.order", "{0}번째 챕터", BigNumberFormat.ToText(order)), 2.2f, ArtPalette.Mustard,
                    PlateHome(i, chapters.Count), true);
                plate.transform.rotation = Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f);
                PanelModels.Create(plate.transform, "OrderPlate", new Vector2(1.6f, 0.36f), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.06f);
            }
        }

        private static Vector3 PackHome(int index, int count)
        {
            var spacing = CardPackView.Width * 1.6f;
            var x = (index - (count - 1) * 0.5f) * spacing;
            return new Vector3(x, CardPackView.Height * 0.5f, 0.4f);
        }

        private static Vector3 PlateHome(int index, int count) =>
            PackHome(index, count) + new Vector3(0f, -CardPackView.Height * 0.5f - 0.15f, -0.5f);

        private static Quaternion PackTilt() => Quaternion.Euler(CameraPose.SelectPitch * 0.5f, 0f, 0f);

        private void UpdatePackInput(Collider hit, bool clicked)
        {
            var pack = hit != null ? hit.GetComponentInParent<CardPackView>() : null;
            var selectable = pack != null && openPacks.Contains(pack);
            if (hoveredPack != null && hoveredPack != pack) hoveredPack.SetHover(false);
            hoveredPack = selectable ? pack : null;
            if (hoveredPack != null) hoveredPack.SetHover(true);
            if (clicked && hoveredPack != null) StartCoroutine(Busy(OpenPack(hoveredPack)));
        }

        /// <summary>팩 열기(§6.7.1): 나머지 팩 물러남 → 뚜껑 → 카드 뒷면으로 부채꼴 → 종류별 앞면 → 보스 패널 슬라이드.</summary>
        private IEnumerator OpenPack(CardPackView pack)
        {
            openedPack = pack;
            pack.SetHover(false);
            foreach (var other in packs.Where(p => p != pack))
                StartCoroutine(Tween.Move(other.transform, other.transform.position + new Vector3(0f, -0.2f, 1.6f), 0.3f, Ease.OutCubic));
            // v2: 맨 오른쪽 팩처럼 부채꼴이 패널 쪽으로 길게 뻗는 팩은 한계 X 안으로 비켜 선다(이름 판도 같이). 닫을 때 제자리로 돌아간다(ClosePack).
            Coroutine slide = null;
            var openX = Mathf.Min(pack.transform.position.x, OpenedPackMaxX);
            if (openX < pack.transform.position.x)
            {
                var shift = new Vector3(openX - pack.transform.position.x, 0f, 0f);
                slide = StartCoroutine(Tween.Move(pack.transform, pack.transform.position + shift, 0.25f, Ease.OutCubic));
                var plate = stageRoot.Find($"Order{packChapter[pack]}");
                if (plate != null) StartCoroutine(Tween.Move(plate, plate.position + shift, 0.25f, Ease.OutCubic));
            }

            yield return pack.OpenLid();
            if (slide != null) yield return slide;

            // 노드 덱 구성: 일반 전투·이벤트는 코어 상수, 엘리트·보스는 한 장씩(T89 5·3·1·1)
            var faces = Enumerable.Repeat(NodeCardFace.GeneralBattle, ChapterNodes.GeneralBattleCount)
                .Concat(Enumerable.Repeat(NodeCardFace.Event, ChapterNodes.EventCount))
                .Append(NodeCardFace.Elite).Append(NodeCardFace.Boss).ToList();
            var spawn = pack.CardSpawnPoint;
            for (var i = 0; i < faces.Count; i++)
            {
                var card = NodeCardView.Create(stageRoot, catalog, $"PackCard{i}");
                card.transform.SetPositionAndRotation(spawn, PackTilt());
                card.ShowBack();
                packCards.Add(card);
                var angle = Mathf.Lerp(-35f, 35f, faces.Count == 1 ? 0.5f : i / (float)(faces.Count - 1));
                var target = pack.transform.position + Quaternion.Euler(0f, 0f, -angle) * new Vector3(0f, CardPackView.Height * 0.95f, 0f)
                             + new Vector3(0f, 0f, -0.05f * i);
                StartCoroutine(Tween.Move(card.transform, target, 0.3f, Ease.OutCubic));
                StartCoroutine(Tween.Rotate(card.transform, PackTilt() * Quaternion.Euler(0f, 0f, -angle), 0.3f, Ease.OutCubic));
                yield return new WaitForSeconds(0.04f);
            }

            yield return new WaitForSeconds(0.3f);
            for (var i = 0; i < faces.Count; i++) StartCoroutine(packCards[i].Flip(faces[i], 0.25f));
            yield return new WaitForSeconds(0.25f);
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
            PanelModels.Create(panel, "Board", new Vector2(w, h), new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.1f);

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
            yield return CameraPose.BlendTo(cam, CameraPose.Orbit(NodeTarget, CameraDistance, CameraPose.SelectPitch), BlendSeconds);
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

        /// <summary>노드 단계를 연다. intro면 보스·엘리트 분리 → 섞기 → 펼침 연출(T87), 아니면 현재 상태로 바로 배치.</summary>
        private IEnumerator NodeStage(bool intro)
        {
            // v2: 옛 자리 (-6.6, -2.6)는 화면 왼쪽 밖으로 반쯤 나갔다(720p x −108~89). 노드 카드 왼쪽 빈 곳으로 옮긴다.
            // 720p 계산(NodeTarget 카메라): 간판 x 141~319(왼쪽 11%·오른쪽 25%), 미리보기 글자 포함 y 309~456. 노드 카드 왼쪽 끝 x 357, 진행 내역 카드 y 505 이상이라 안 겹친다.
            healthMeter = HealthMeterView.Create(stageRoot, catalog, new Vector3(-4.6f, 0.75f, -1.2f), CameraPose.SelectPitch);
            healthMeter.Show(run.Health);

            asideBoss = MakeNode("AsideBoss", AsideSpot + new Vector3(0.6f, NodeCardView.Height * 0.5f, 0f));
            asideBoss.ShowFaceImmediate(NodeCardFace.Boss);
            asideElite = MakeNode("AsideElite", AsideSpot + new Vector3(-0.6f, NodeCardView.Height * 0.5f, 0f));
            asideElite.ShowFaceImmediate(NodeCardFace.Elite);
            asideElite.gameObject.SetActive(EliteStillAside());

            BuildHistory();

            if (run.Phase == RunPhase.NodePreview)
            {
                // 덱 구성 보이기 → 엎기 → 리플 섞기 2회 → 코어 확정(ConfirmNodePreview) 뒤 전부 뒷면으로 펼침(T87)
                var preview = run.NodePreview.Select(ToFace).ToList();
                var deck = new List<NodeCardView>();
                for (var i = 0; i < preview.Count; i++)
                {
                    var card = MakeNode($"Deck{i}", DeckSpot(i));
                    card.ShowFaceImmediate(preview[i]);
                    deck.Add(card);
                }

                if (intro) yield return new WaitForSeconds(0.6f);
                foreach (var card in deck) StartCoroutine(FlipDown(card, 0.25f));
                yield return new WaitForSeconds(0.3f);
                yield return Riffle(deck, intro ? 2 : 1);
                foreach (var card in deck) Destroy(card.gameObject);

                run.ConfirmNodePreview();
                intro = true;
            }
            else if (run.IsElitePreviewPending)
            {
                // T88: 엘리트 카드가 가운데로 내려와 1초 보이고 엎어져 뒷면 줄에 섞인다(코어가 뒷면 번호를 새로 매김).
                yield return Tween.Move(asideElite.transform, NodeTarget + new Vector3(0f, NodeCardView.Height * 0.6f, -0.6f), 0.4f, Ease.OutCubic);
                yield return new WaitForSeconds(1f);
                yield return FlipDown(asideElite, 0.3f);
                yield return Tween.Move(asideElite.transform, DeckSpot(0), 0.3f, Ease.OutCubic);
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
                var view = MakeNode($"Node{nodes[i].Id}", animate ? DeckSpot(0) : FanSpot(i, nodes.Count));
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

            flipHint = PrimitiveFactory.Text(stageRoot, "FlipHint", string.Empty, 2.2f, ArtPalette.Mustard,
                NodeTarget + new Vector3(0f, 0.35f, 0.4f), true);
            flipHint.transform.rotation = Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f);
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
                    : string.Empty;
        }

        private void UpdateNodeInput(Collider hit, bool clicked)
        {
            var view = hit != null ? hit.GetComponentInParent<NodeCardView>() : null;
            var pending = run.PendingNodeFlips;
            // 뒤집을 장수가 남았으면 뒷면 카드만, 다 채웠으면 앞면 카드만 누를 수 있다(뒷면 직접 진입 없음).
            var selectable = view != null && nodeIds.ContainsKey(view) && (pending > 0 ? !view.IsFaceUp : view.IsFaceUp);
            if (hoveredNode != null && hoveredNode != view) Lift(hoveredNode, false);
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
            view.transform.position = on ? home + new Vector3(0f, 0.12f, 0f) : home;
        }

        private int IndexOf(NodeCardView view) => nodeViews.Values.ToList().IndexOf(view);

        /// <summary>고른 카드를 가운데로 0.3초 옮겨 1.3배로 키우고 「들어가기」 간판을 띄운다.</summary>
        private IEnumerator Present(NodeCardView view)
        {
            view.SetHighlight(true);
            var center = NodeTarget + new Vector3(0f, NodeCardView.Height * 0.75f, -1.2f);
            StartCoroutine(Tween.Scale(view.transform, Vector3.one * 1.3f, 0.3f, Ease.OutCubic));
            yield return Tween.Move(view.transform, center, 0.3f, Ease.OutCubic);

            enterSign = PrimitiveFactory.Empty(stageRoot, "EnterSign").transform;
            enterSign.SetPositionAndRotation(center + new Vector3(0f, -NodeCardView.Height * 0.85f, -0.3f),
                Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f));
            enterButton = Button(enterSign, "Enter", UiText.Get("node.enter", "들어가기"), ArtPalette.Mustard, Vector3.zero);
        }

        private IEnumerator CancelChoice()
        {
            Destroy(enterSign.gameObject);
            enterSign = null;
            chosenNode.SetHighlight(false);
            StartCoroutine(Tween.Scale(chosenNode.transform, Vector3.one, 0.3f, Ease.OutCubic));
            yield return Tween.Move(chosenNode.transform, chosenHome, 0.3f, Ease.OutCubic);
            chosenNode = null;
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
                var card = MakeNode($"Used{used[i].Id}", new Vector3(-5.2f + i * (NodeCardView.Width + 0.15f), 0.02f, -2.9f));
                card.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 진행 내역은 테이블에 앞면으로 눕힌다
                card.ShowFaceImmediate(ToFace(used[i].Kind.Value));
            }
        }

        private static Vector3 DeckSpot(int index) => NodeTarget + new Vector3(0f, NodeCardView.Height * 0.5f + index * 0.01f, 1.6f);

        private static Vector3 FanSpot(int index, int count)
        {
            var spacing = NodeCardView.Width + 0.25f;
            var x = (index - (count - 1) * 0.5f) * spacing;
            return NodeTarget + new Vector3(x, NodeCardView.Height * 0.5f, 1.6f - Mathf.Abs(x) * 0.08f);
        }

        /// <summary>리플 섞기(§6.7.1): 덱을 두 덩이로 갈라 좌우로 벌렸다가 번갈아 끼워 모은다. 회당 0.35초.</summary>
        private IEnumerator Riffle(IReadOnlyList<NodeCardView> deck, int times)
        {
            for (var round = 0; round < times; round++)
            {
                for (var i = 0; i < deck.Count; i++)
                {
                    var side = i % 2 == 0 ? -1f : 1f;
                    StartCoroutine(Tween.Move(deck[i].transform, DeckSpot(i) + new Vector3(side * 0.7f, 0f, 0f), 0.15f, Ease.OutCubic));
                }

                yield return new WaitForSeconds(0.15f);
                for (var i = 0; i < deck.Count; i++)
                    StartCoroutine(Tween.Move(deck[i].transform, DeckSpot((i * 3) % deck.Count), 0.2f, Ease.InOutCubic));
                yield return new WaitForSeconds(0.2f);
            }
        }

        private NodeCardView MakeNode(string name, Vector3 position)
        {
            var card = NodeCardView.Create(stageRoot, catalog, name);
            card.transform.SetPositionAndRotation(position, Quaternion.Euler(CameraPose.SelectPitch * 0.5f, 0f, 0f));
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
            var baseRotation = view.transform.rotation;
            var half = duration * 0.5f;
            yield return Tween.Rotate(view.transform, baseRotation * Quaternion.Euler(0f, 90f, 0f), half, Ease.InOutCubic);
            view.ShowBack();
            yield return Tween.Rotate(view.transform, baseRotation, half, Ease.InOutCubic);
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
        /// 적 덱 행의 주사위별 면 두 줄: 「1번 a/b/… · 2번 …」「3번 … · 4번 …」(battle.enemy.dieFaces, 값은 덱 정의 그대로).
        /// 한 줄에 다 들어가지 않으면 줄바꿈하지 않고 글자를 줄여 맞춘다(주사위마다 면이 달라도 줄 수가 늘지 않는다).
        /// </summary>
        private static void DeckFaceLines(Transform parent, IReadOnlyList<IReadOnlyList<int>> diceFaces, ref float y)
        {
            const float size = 1.7f;
            const float width = 4.0f;
            for (var line = 0; line < 2; line++)
            {
                var entries = new List<string>();
                for (var die = line * 2; die < diceFaces.Count && die < line * 2 + 2; die++)
                    entries.Add(UiText.Format("battle.enemy.dieFaces", "{0}번 {1}",
                        BigNumberFormat.ToText(die + 1), string.Join("/", diceFaces[die])));
                if (entries.Count == 0) continue;

                var text = PrimitiveFactory.Text(parent, "DieFaces", string.Join(" · ", entries), size, ArtPalette.Bone,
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

        /// <summary>노드 구성 한 줄: 종류 색 작은 카드 도형 + 종류 글자 + 장수(§6.2 색 + 글자).</summary>
        private static void KindLine(Transform parent, NodeCardFace face, int count, ref float y)
        {
            var color = KindColor(face);
            PrimitiveFactory.Quad(parent, "KindChip", new Vector2(0.22f, 0.31f), MaterialLibrary.Unlit(color), new Vector3(-1.6f, y, -0.02f));
            var label = PrimitiveFactory.Text(parent, "Kind", KindText(face), 1.9f, color, new Vector3(-1.35f, y, -0.02f), true,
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
