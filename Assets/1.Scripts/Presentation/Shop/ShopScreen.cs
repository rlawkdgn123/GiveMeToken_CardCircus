using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App.Runs;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Shop
{
    /// <summary>
    /// 상점 화면 진입점(SCREEN_PLAN P6~P7, ART_BIBLE §6.6). 씬에는 빈 루트 + 이 컴포넌트 하나만 두고,
    /// 모든 사물은 Initialize가 런타임에 코드로 만든다.
    /// 화면은 규칙을 계산하지 않는다: ShopViewModel(Core 상태 스냅샷)을 보이고, 입력은 IShopCommands로만 보낸다.
    /// 좌표계: 전투와 같은 16 × 9 테이블(XZ 평면) 위에 3D 노점(뒷벽·지붕·계단식 선반)을 세우고, 미리보기·확대 카드·모달은
    /// 카메라 앞 공중의 화면 평행 보드(Board)에 둔다(-z가 보는 쪽).
    /// </summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        private enum Mode { Browse, PickDie, PickFace, Confirm }

        private sealed class ItemView
        {
            public ShopItemView Item;
            public Transform Root;
            public GameObject Border;
            public ShopHotspot Hotspot;
            public float Hover;
            public float Pop = 1f;
            public float ShakeX;
            public bool Hovered;
            public Vector3 BasePosition;
        }

        // 호버: 위로 커지지 않고 카메라 쪽(앞)으로 나와 커 보이게 한다(천막·옆 표지를 덮지 않음).
        private const float HoverScale = 0.03f;
        private const float HoverLift = 0.5f;
        private const float TextZ = -0.05f;

        // 토스트(보드 로컬 단위): 글자는 폭 한도 안에서 줄바꿈하고, 뒷판은 글자 크기에 여백을 더한다(글자를 줄이지 않는다).
        private const float ToastMinWidth = 2.4f;
        private const float ToastMinHeight = 0.5f;
        private const float ToastMaxWidth = 7.0f;
        private const float ToastPad = 0.5f;
        private const float ToastPlateZ = -0.1f;  // 미리보기 띠(z 0.02)와 같은 자리라 그 앞에 둔다
        private const float ToastTextZ = -0.16f;

        private Func<ShopViewModel> capture;
        private IShopCommands commands;
        private IShopTextSource texts;
        private readonly Battle.ICardTextSource cardTexts = new Battle.DefaultCardTextSource();
        private IShopPointer pointer;
        private Camera cam;
        [SerializeField] private ArtSlotCatalog catalog;
        private Action onLeave;

        private ShopViewModel vm;
        private Mode mode;
        private ShopItemView pendingItem;
        private int pendingTarget;
        private bool closed;

        private Transform board;
        private Transform itemsRoot;
        private Transform previewRoot;
        private Transform previewPanel;
        private Transform enlargedRoot;
        private Transform modalRoot;
        private Battle.HealthMeterView healthMeter;
        private BigNumberText rerollCostText;
        private Transform leverArm;
        private Transform leverSlot;
        private Transform leverCostRoot;
        private Transform vignette;
        private TextMeshPro toast;
        private Transform toastPlate;
        private Transform leverWarn;
        private TextMeshPro warnBubble;
        private Coroutine toastRoutine;
        private ShopHotspot leverHotspot;
        private ShopHotspot exitHotspot;
        private ShopHotspot hovered;
        private CardListPanel deckPanel;
        private bool deckWasOpen;
        private Transform removeRoot;
        private ShopHotspot removeHotspot;
        private readonly List<ItemView> itemViews = new List<ItemView>();

        private void Awake()
        {
            MaterialLibrary.Configure(catalog);
        }

        private void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;

        private void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;

        /// <summary>렌더 직전마다 비네트를 그 카메라의 실제 출력 비율에 맞춘다(전투와 같은 방식).</summary>
        private void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera rendering)
        {
            if (rendering == cam) FitVignette();
        }

        private void FitVignette()
        {
            if (vignette == null || cam == null) return;
            const float distance = 1f;
            var height = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            vignette.localPosition = new Vector3(0f, 0f, distance);
            vignette.localRotation = Quaternion.identity;
            var aspect = cam.pixelHeight > 0 ? (float)cam.pixelWidth / cam.pixelHeight : cam.aspect;
            vignette.localScale = new Vector3(height * aspect * 1.02f, height * 1.02f, 1f);
        }

        public ShopViewModel Current => vm;
        public bool IsClosed => closed;

        /// <summary>실제 런 진행(RunProgression)에 연결해 시작한다. 상점 단계(Phase.Shop)여야 한다.</summary>
        public void Initialize(RunProgression run, Camera camera, IShopPointer shopPointer, Action leaveShop = null,
            ArtSlotCatalog artCatalog = null, IShopTextSource textSource = null,
            IShopFatalitySource fatalitySource = null)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            var fatality = fatalitySource ?? new RunShopFatalitySource(run);
            Initialize(() => ShopViewModel.Capture(run, fatality), new RunShopCommands(run), camera, shopPointer,
                leaveShop, artCatalog, textSource);
        }

        /// <summary>스냅샷 공급자와 명령을 직접 받는 시작. 화면 단독 확인·테스트용 가짜 구현을 연결할 수 있다.</summary>
        public void Initialize(Func<ShopViewModel> captureView, IShopCommands shopCommands, Camera camera,
            IShopPointer shopPointer, Action leaveShop = null, ArtSlotCatalog artCatalog = null,
            IShopTextSource textSource = null)
        {
            capture = captureView ?? throw new ArgumentNullException(nameof(captureView));
            commands = shopCommands ?? throw new ArgumentNullException(nameof(shopCommands));
            pointer = shopPointer;
            onLeave = leaveShop;
            if (artCatalog != null)
            {
                catalog = artCatalog;
                MaterialLibrary.Configure(catalog);
            }

            texts = textSource ?? new DefaultShopTextSource();
            cam = camera != null ? camera : (Camera.main != null ? Camera.main : new GameObject("ShopCamera").AddComponent<Camera>());

            Battle.BattleTableArt.RegisterAll();
            Battle.BattleCardArt.RegisterAll();
            ShopPlaceholderArt.RegisterAll();

            BuildStage();
            BuildStatic();
            Refresh(false);
        }

        // ───────────────────────── 무대(카메라·테이블·조명·노점) ─────────────────────────

        private void BuildStage()
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ArtPalette.Void;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80f;
            CameraPose.Orbit(ShopLayout.CameraTarget, ShopLayout.CameraDistance, ShopLayout.CameraPitch).ApplyTo(cam);

            // 비네트는 카메라 자식(전투와 같은 슬롯·같은 맞춤 방식)
            var vignetteSlot = ArtResolver.CreateSlot(cam.transform, ArtSlotKeys.FrameVignette, catalog);
            vignetteSlot.name = "Slot[Frame.Vignette]";
            vignette = vignetteSlot.transform;
            FitVignette();

            BuildTable();
            BuildLights();
            BuildBackdrop();

            // 화면 평행 보드: 카메라 앞 공중에 띄운 2D 성격의 띠(미리보기·확대 카드·확인 모달·토스트). -z가 보는 쪽.
            board = new GameObject("Board").transform;
            board.SetParent(transform, false);
            board.SetPositionAndRotation(cam.transform.position + cam.transform.forward * ShopLayout.BoardDistance,
                cam.transform.rotation);
            board.localScale = Vector3.one * ShopLayout.BoardScale;
            itemsRoot = Empty(transform, "Items");
            previewRoot = Empty(board, "Preview");
            enlargedRoot = Empty(board, "EnlargedCard");
            modalRoot = Empty(board, "Modal");
        }

        /// <summary>전투 BattleScreen.BuildTable과 같은 방식·크기(16 × 9, 레일 0.5/0.35).</summary>
        private void BuildTable()
        {
            var tableRoot = Empty(transform, "Table");
            var cloth = ArtResolver.CreateSlot(tableRoot, ArtSlotKeys.TableCloth, catalog);
            cloth.transform.localScale = new Vector3(ShopLayout.TableWidth, 1f, ShopLayout.TableDepth);

            var w = ShopLayout.TableWidth;
            var d = ShopLayout.TableDepth;
            var t = Battle.BattleLayout.RailThickness;
            var h = Battle.BattleLayout.RailHeight;
            AddRail(tableRoot, "Rail.Far", new Vector3(0f, h * 0.5f - 0.02f, d * 0.5f + t * 0.5f), new Vector3(w + t * 2f, h, t));
            // 앞 레일은 전투와 같이 낮게(0.12) 둔다.
            const float nearH = 0.12f;
            AddRail(tableRoot, "Rail.Near", new Vector3(0f, nearH * 0.5f - 0.02f, -d * 0.5f - t * 0.5f), new Vector3(w + t * 2f, nearH, t));
            AddRail(tableRoot, "Rail.Left", new Vector3(-w * 0.5f - t * 0.5f, h * 0.5f - 0.02f, 0f), new Vector3(t, h, d));
            AddRail(tableRoot, "Rail.Right", new Vector3(w * 0.5f + t * 0.5f, h * 0.5f - 0.02f, 0f), new Vector3(t, h, d));

            var cornerX = w * 0.5f + t * 0.5f;
            var cornerZ = d * 0.5f + t * 0.5f;
            AddCorner(tableRoot, "Corner.FL", new Vector3(-cornerX, h + 0.12f, cornerZ));
            AddCorner(tableRoot, "Corner.FR", new Vector3(cornerX, h + 0.12f, cornerZ));
            AddCorner(tableRoot, "Corner.NL", new Vector3(-cornerX, h + 0.12f, -cornerZ));
            AddCorner(tableRoot, "Corner.NR", new Vector3(cornerX, h + 0.12f, -cornerZ));
        }

        private void AddRail(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.TableRail, catalog, position);
            slot.name = $"Slot[{name}]";
            slot.transform.localScale = size;
        }

        private void AddCorner(Transform parent, string name, Vector3 position)
        {
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.TableCorner, catalog, position);
            slot.name = $"Slot[{name}]";
            slot.transform.localScale = Vector3.one * 0.3f;
        }

        /// <summary>전투 BattleScreen.BuildLights 값 그대로(촛불 스포트·ambient·reflection 0·skybox null·모서리 점광 2개). 상점 전용 조명은 두지 않는다.</summary>
        private void BuildLights()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.12f, 0.11f);
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0f;

            var lights = Empty(transform, "Lights");

            var spot = new GameObject("Spotlight");
            spot.transform.SetParent(lights, false);
            spot.transform.position = new Vector3(0f, 11f, -3.5f);
            spot.transform.LookAt(new Vector3(0f, 0f, 0.4f));
            var spotLight = spot.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.color = new Color32(0xFF, 0xD9, 0xA8, 0xFF);
            spotLight.intensity = 150f;
            spotLight.range = 30f;
            spotLight.spotAngle = 75f;
            spotLight.innerSpotAngle = 40f;
            spotLight.shadows = LightShadows.Soft;

            AddPointLight(lights, "Bulb.FL", new Vector3(-8.3f, 1.2f, 4.7f), 8f);
            AddPointLight(lights, "Bulb.FR", new Vector3(8.3f, 1.2f, 4.7f), 8f);
        }

        private static void AddPointLight(Transform parent, string name, Vector3 position, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = ArtPalette.Candle;
            light.intensity = intensity;
            light.range = 6f;
            light.shadows = LightShadows.None;
        }

        /// <summary>천막 뒷벽과 바닥. 테이블 밖은 빛이 거의 닿지 않는 어둠이다(전투와 같은 값).</summary>
        private void BuildBackdrop()
        {
            var backdrop = Empty(transform, "Backdrop");
            var tent = ArtResolver.CreateSlot(backdrop, ArtSlotKeys.BackdropTent, catalog, new Vector3(0f, 7f, 10f));
            tent.transform.localScale = new Vector3(44f, 22f, 1f);
            PrimitiveFactory.Quad(backdrop, "Floor", new Vector2(60f, 40f),
                MaterialLibrary.Lit(ArtPalette.Void, 0.05f), new Vector3(0f, -0.6f, 0f), facingUp: true);
        }

        private void BuildStatic()
        {
            BuildStall();

            // 미리보기 띠 바탕(화면 평행 보드)
            var panel = Empty(board, "PreviewPanel");
            previewPanel = panel;
            panel.gameObject.SetActive(false);
            // 두께·테두리가 있는 3D 판(PanelModels). 앞면 z=0, 글자는 그 앞(-z)에 둔다.
            PanelModels.Create(panel, "PreviewPlaque", ShopLayout.PreviewSize + new Vector2(0.1f, 0.1f),
                new Vector3(ShopLayout.PreviewCenter.x, ShopLayout.PreviewCenter.y, 0.02f),
                ArtPalette.Darken(ArtPalette.Rail, 0.35f), 0.14f);

            BuildLever();
            BuildExit();
            BuildDeckSign();
            removeRoot = Empty(transform, "RemoveSlotRoot");
            BuildHealth();

            // 토스트 뒷판(3D 판): 메시지가 있을 때만 보이고, 크기는 ShowToast가 글자에 맞춘다(기본 2.4x0.5).
            toastPlate = PanelModels.Create(board, "ToastPlate", new Vector2(ToastMinWidth, ToastMinHeight),
                new Vector3(ShopLayout.BoardToastCenter.x, ShopLayout.BoardToastCenter.y, ToastPlateZ),
                ArtPalette.Soot, 0.08f).transform;
            toastPlate.gameObject.SetActive(false);
            toast = PrimitiveFactory.Text(board, "Toast", string.Empty, 2.2f, ArtPalette.Candle,
                new Vector3(ShopLayout.BoardToastCenter.x, ShopLayout.BoardToastCenter.y, ToastTextZ), true);
            toast.textWrappingMode = TextWrappingModes.Normal;
            toast.rectTransform.sizeDelta = new Vector2(ToastMaxWidth, ToastMinHeight);
            // 사망 경고(§6.11): 체력 간판 위 「현재 → 결제 후」(HealthMeterView)와 호버 말풍선 한 줄. 평소엔 비어 있다.
            warnBubble = Label(board, "WarnBubble", string.Empty, 0.18f, ArtPalette.Blood, ShopLayout.BoardWarnCenter);
        }

        /// <summary>
        /// 노점: 테이블 뒤쪽 뒷벽 상자 + 줄무늬 지붕 + 계단식 선반 두 단(두께 있는 Cube).
        /// 뒤·위 단 상면 높이 1.2에 주사위 6칸, 앞·아래 단 상면 높이 0.4에 카드 3칸.
        /// </summary>
        private void BuildStall()
        {
            var stall = Empty(transform, "Stall");
            var diceWidth = ShopLayout.DiceShelfHalfWidth * 2f;
            var cardWidth = ShopLayout.CardShelfHalfWidth * 2f;

            AddBlock(stall, "Wall", new Vector3(0f, ShopLayout.WallHeight * 0.5f, ShopLayout.WallFrontZ + ShopLayout.WallThickness * 0.5f),
                new Vector3(15.6f, ShopLayout.WallHeight, ShopLayout.WallThickness));
            AddBlock(stall, "DiceShelf",
                new Vector3(0f, ShopLayout.DiceShelfTop * 0.5f, (ShopLayout.DiceShelfFrontZ + ShopLayout.WallFrontZ) * 0.5f),
                new Vector3(diceWidth, ShopLayout.DiceShelfTop, ShopLayout.WallFrontZ - ShopLayout.DiceShelfFrontZ));
            AddBlock(stall, "CardShelf",
                new Vector3(0f, ShopLayout.CardShelfTop * 0.5f, (ShopLayout.CardShelfFrontZ + ShopLayout.DiceShelfFrontZ) * 0.5f),
                new Vector3(cardWidth, ShopLayout.CardShelfTop, ShopLayout.DiceShelfFrontZ - ShopLayout.CardShelfFrontZ));

            // 선반 앞 모서리의 Mustard 띠(윗면)
            var edge = MaterialLibrary.Unlit(ArtPalette.Mustard);
            PrimitiveFactory.Quad(stall, "DiceEdge", new Vector2(diceWidth, 0.06f), edge,
                new Vector3(0f, ShopLayout.DiceShelfTop + 0.005f, ShopLayout.DiceShelfFrontZ + 0.04f), facingUp: true);
            PrimitiveFactory.Quad(stall, "CardEdge", new Vector2(cardWidth, 0.06f), edge,
                new Vector3(0f, ShopLayout.CardShelfTop + 0.005f, ShopLayout.CardShelfFrontZ + 0.04f), facingUp: true);

            // 줄무늬 지붕: 앞이 낮은 12도 판. 슬롯 scale = (너비, 판 길이, 1), 기본 쿼드가 위를 보게 X축 78도.
            var canopy = ArtResolver.CreateSlot(stall, ArtSlotKeys.ShopCanopy, catalog, new Vector3(0f, 3.95f, 4.3f));
            canopy.name = "Slot[Shop.Canopy]";
            canopy.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            canopy.transform.localScale = new Vector3(15.6f, 1.65f, 1f);

            AddStandingSign(stall, "DiceRowSign", ShopLayout.DiceRowSignFoot, ShopLayout.RowSignSize, ShopStrings.DiceRow);
            AddStandingSign(stall, "CardRowSign", ShopLayout.CardRowSignFoot, ShopLayout.RowSignSize, ShopStrings.CardRow);
        }

        private void AddBlock(Transform parent, string name, Vector3 position, Vector3 size)
        {
            // 벽·선반은 Shop.Shelf 슬롯(상자)으로 만든다. 슬롯이 실제 그림/모델로 바뀌어도 위치·크기 규칙은 같다.
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopShelf, catalog, position);
            slot.name = $"Slot[{name}]";
            slot.transform.localScale = size;
        }

        /// <summary>발밑 피벗에서 카메라 pitch의 절반만 뒤로 기울인 줄 이름 간판.</summary>
        private void AddStandingSign(Transform parent, string name, Vector3 foot, Vector2 size, string label)
        {
            var root = Empty(parent, name, foot);
            root.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var slot = ArtResolver.CreateSlot(root, ArtSlotKeys.ShopRowSign, catalog, new Vector3(0f, size.y * 0.5f, 0f));
            slot.transform.localScale = new Vector3(size.x, size.y, 1f);
            Label(root, "SignText", label, 0.2f, ArtPalette.Bone, new Vector2(0f, size.y * 0.5f));
        }

        /// <summary>리롤 레버: 테이블 오른쪽 위 사물. 다음 리롤 비용은 앞 명판(가격 원)에 NextRerollCost 그대로 올린다.</summary>
        private void BuildLever()
        {
            var leverRoot = Empty(transform, "Lever", ShopLayout.LeverFoot);
            leverRoot.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var slot = ArtResolver.CreateSlot(leverRoot, ArtSlotKeys.ShopRerollLever, catalog, new Vector3(0f, 0.95f, 0f));
            slot.transform.localScale = Vector3.one * 1.7f;
            leverSlot = slot.transform;
            leverArm = slot.transform.Find("RerollLever/" + ShopPlaceholderArt.ArmName);
            Label(leverRoot, "LeverLabel", ShopStrings.Reroll, 0.2f, ArtPalette.Bone, new Vector2(0f, 2.05f));

            // 비용 명판: 가격표(Mustard 원판)를 테이블에 눕혀(65도) 잉크색 숫자를 올린다.
            leverCostRoot = Empty(transform, "LeverCost", ShopLayout.LeverCostFoot + Vector3.up * (0.375f * Mathf.Cos(ShopLayout.PriceTilt * Mathf.Deg2Rad)));
            leverCostRoot.localRotation = Quaternion.Euler(ShopLayout.PriceTilt, 0f, 0f);
            // 명판: 두께 있는 3D 판(PanelModels 1.1x0.75, Mustard 면 + 잉크색 숫자)
            PanelModels.Create(leverCostRoot, "CostPlate", new Vector2(1.1f, 0.75f), Vector3.zero, ArtPalette.Mustard, 0.1f);
            var cost = Label(leverCostRoot, "LeverCostText", "-", 0.3f, ArtPalette.Ink, Vector2.zero, -0.06f);
            rerollCostText = cost.gameObject.AddComponent<BigNumberText>();

            leverHotspot = Hit(leverRoot, "LeverHit", new Vector2(1.3f, 2.1f), new Vector2(0f, 1.0f));
            leverHotspot.Click = () => OnLeverClicked(false);
            leverHotspot.Hover = OnLeverHover;
        }

        /// <summary>나가기: 테이블 왼쪽 앞에 세운 팻말(기둥 + 기울인 판).</summary>
        private void BuildExit()
        {
            var exitRoot = Empty(transform, "Exit", ShopLayout.ExitFoot);
            PrimitiveFactory.Cube(exitRoot, "Post", new Vector3(0.12f, 0.9f, 0.12f),
                MaterialLibrary.Lit(ArtPalette.Rail, 0.25f), new Vector3(0f, 0.45f, 0f));
            var sign = Empty(exitRoot, "Sign", new Vector3(0f, 0.9f, 0f));
            sign.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);

            var c = new Vector2(0f, 0.31f);
            var slot = ArtResolver.CreateSlot(sign, ArtSlotKeys.ShopExitSign, catalog, new Vector3(c.x, c.y, 0f));
            slot.transform.localScale = new Vector3(1.9f, 0.62f, 1f);
            // 왼쪽을 가리키는 화살표(회전한 직육면체 두 개 + 가로 막대)
            var arrow = Empty(sign, "ExitArrow");
            var mat = MaterialLibrary.Unlit(ArtPalette.Bone);
            var ax = c.x - 0.62f;
            PrimitiveFactory.Cube(arrow, "Bar", new Vector3(0.32f, 0.06f, 0.01f), mat, new Vector3(ax + 0.08f, c.y, -0.03f));
            var up = PrimitiveFactory.Cube(arrow, "Up", new Vector3(0.2f, 0.06f, 0.01f), mat, new Vector3(ax - 0.04f, c.y + 0.07f, -0.03f));
            up.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var down = PrimitiveFactory.Cube(arrow, "Down", new Vector3(0.2f, 0.06f, 0.01f), mat, new Vector3(ax - 0.04f, c.y - 0.07f, -0.03f));
            down.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            Label(sign, "ExitText", ShopStrings.Exit, 0.24f, ArtPalette.Bone, new Vector2(c.x + 0.25f, c.y));

            exitHotspot = Hit(sign, "ExitHit", new Vector2(1.9f, 0.62f), c);
            exitHotspot.Click = OnExitClicked;
        }

        /// <summary>덱 보기: 테이블 앞 왼쪽에 세운 팻말(기둥 + 기울인 판). 누르면 공용 카드 목록을 보기 전용으로 연다.</summary>
        private void BuildDeckSign()
        {
            var size = ShopLayout.DeckSignSize;
            var root = Empty(transform, "DeckSign", ShopLayout.DeckSignFoot);
            PrimitiveFactory.Cube(root, "Post", new Vector3(0.12f, 0.6f, 0.12f),
                MaterialLibrary.Lit(ArtPalette.Rail, 0.25f), new Vector3(0f, 0.3f, 0f));
            var sign = Empty(root, "Sign", new Vector3(0f, 0.6f, 0f));
            sign.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var c = new Vector2(0f, size.y * 0.5f);
            var slot = ArtResolver.CreateSlot(sign, ArtSlotKeys.ShopRowSign, catalog, new Vector3(c.x, c.y, 0f));
            slot.transform.localScale = new Vector3(size.x, size.y, 1f);
            var text = Label(sign, "DeckText", ShopStrings.DeckView, 0.22f, ArtPalette.Bone, c);
            FitText(text, new Vector2(size.x * 0.9f, size.y * 0.8f), 1f, 2.2f, false);

            var hotspot = Hit(sign, "DeckHit", size, c);
            hotspot.Hover = on => text.color = on ? (Color)ArtPalette.Candle : ArtPalette.Bone;
            hotspot.Click = OnDeckClicked;
        }

        /// <summary>
        /// 카드 제거 서비스 칸(고정 1칸, T76): 아랫단 선반 오른쪽 연장 자리, Blood 띠 테두리. 가격·가능 여부·이유는
        /// Core 견적(vm.Removal) 그대로. 상점을 다시 읽을 때마다 새로 그린다. NotOffered(vm.Removal null)면 칸을 숨긴다.
        /// </summary>
        private void RefreshRemoveSlot()
        {
            ClearChildren(removeRoot);
            removeHotspot = null;
            var removal = vm.Removal;
            if (removal == null) return;

            var root = Empty(removeRoot, "RemoveSlot", ShopLayout.RemoveSlotFoot);
            var stand = Empty(root, "Stand");
            stand.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var face = Empty(stand, "Face", new Vector3(0f, ShopLayout.CardHeight * 0.5f, 0f));
            Quad(face, "BloodBorder", new Vector2(ShopLayout.CardWidth + 0.14f, ShopLayout.CardHeight + 0.14f),
                ArtPalette.Blood, new Vector3(0f, 0f, 0.02f));
            var card = ArtResolver.CreateSlot(face, ArtSlotKeys.ShopItemCard, catalog);
            card.transform.localScale = new Vector3(ShopLayout.CardWidth, ShopLayout.CardHeight, 1f);
            var nameLabel = Label(face, "Name", ShopStrings.RemoveName, 0.24f, ArtPalette.Ink, new Vector2(0f, 0.45f));
            FitText(nameLabel, new Vector2(1.3f, 0.4f), 1f, 2.4f, false);
            if (removal.IsAvailable)
            {
                var effectLabel = Label(face, "Effect", ShopStrings.RemoveEffect, 0.15f, ArtPalette.Ink, new Vector2(0f, -0.2f));
                FitText(effectLabel, new Vector2(1.3f, 0.7f), 0.7f, 1.5f, true);
            }
            else
            {
                // 불가: 효과 문구는 숨기고 같은 자리에 이유 문구만 둔다(겹침 방지).
                // 반투명 덮개는 글자 정렬에 묻히므로, 불투명 어두운 판을 효과 자리에 깔고 그 앞(-z)에 Bone 글자를 둔다.
                Quad(face, "ReasonPlate", new Vector2(ShopLayout.CardWidth * 0.9f, 0.85f),
                    ArtPalette.Soot, new Vector3(0f, -0.2f, -0.04f));
                var reason = Label(face, "Reason", RemovalReason(removal.Block), 0.15f, ArtPalette.Bone,
                    new Vector2(0f, -0.2f), -0.12f);
                FitText(reason, new Vector2(1.4f, 0.8f), 0.6f, 1.5f, true); // 이유 판(폭 1.485 x 높이 0.85) 안쪽 가득
            }

            // 가격 원: 선반 앞 모서리에 65도로 눕힘. 값은 Core 견적 그대로, 치명이면 Blood 링 + 경고 아이콘.
            var price = Empty(root, "Price",
                new Vector3(0f, ShopLayout.PriceDiameter * 0.5f * Mathf.Cos(ShopLayout.PriceTilt * Mathf.Deg2Rad) + 0.02f,
                    -ShopLayout.PriceFrontOffset));
            price.localRotation = Quaternion.Euler(ShopLayout.PriceTilt, 0f, 0f);
            var fatal = removal.IsAvailable && removal.WouldBeFatal;
            if (fatal)
            {
                var ring = PrimitiveFactory.Cylinder(price, "FatalRing", 0.66f, 0.08f,
                    MaterialLibrary.Unlit(ArtPalette.Blood), new Vector3(0f, 0f, 0.014f));
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                AddWarningIcon(price, new Vector2(-0.55f, 0f));
            }

            var coin = ArtResolver.CreateSlot(price, ArtSlotKeys.ShopPriceTag, catalog, Vector3.zero);
            coin.transform.localScale = new Vector3(ShopLayout.PriceDiameter, ShopLayout.PriceDiameter, 1f);
            var priceColor = fatal ? ArtPalette.Blood : ArtPalette.Ink;
            var priceLabel = Label(price, "Price", "-", 0.3f, priceColor, Vector2.zero, -0.06f);
            if (removal.Price.HasValue)
                priceLabel.gameObject.AddComponent<BigNumberText>().Show(removal.Price.Value, 4.4f, priceColor);

            removeHotspot = Hit(face, "Hit", new Vector2(ShopLayout.CardWidth, ShopLayout.CardHeight), Vector2.zero);
            removeHotspot.Interactable = mode == Mode.Browse;
            removeHotspot.Hover = on =>
            {
                if (mode != Mode.Browse) return;
                ShowFatalHint(on && fatal ? removal.Fatal : null);
            };
            removeHotspot.Click = OnRemoveClicked;
        }

        private string RemovalReason(CardRemovalBlock block)
        {
            switch (block)
            {
                case CardRemovalBlock.UsedThisVisit: return ShopStrings.RemoveUsed;
                case CardRemovalBlock.DeckAtMinimum:
                    // 최소 덱 장수는 Core 설정 값(RunProgression.MinimumDeckSize, 화면 상수 아님). 없으면 숫자 없는 문구.
                    return ShopStrings.RemoveBlocked(vm.MinimumDeckSize);
                case CardRemovalBlock.NoRemovableCard: return ShopStrings.RemoveNoRemovableCard;
                default: return string.Empty;
            }
        }

        /// <summary>카드 제거 클릭: 불가면 이유를 알리고, 가능하면 덱 목록을 선택 모드로 연다(카드 고르기 → 확인 → 실행).</summary>
        private void OnRemoveClicked()
        {
            if (mode != Mode.Browse || closed || DeckOpen) return;
            var removal = vm.Removal;
            if (removal == null) return;
            if (!removal.IsAvailable)
            {
                ShowToast(RemovalReason(removal.Block));
                return;
            }

            OpenDeckList(ShopStrings.RemoveName, OnRemovePicked);
        }

        private void OnRemovePicked(CardListEntry entry)
        {
            var deckIndex = -1;
            for (var i = 0; i < vm.Deck.Count; i++)
            {
                if (vm.Deck[i].Id != entry.Definition.Id) continue;
                deckIndex = i;
                break;
            }

            if (deckIndex < 0) return;
            if (deckPanel != null) deckPanel.Close();
            var fatal = vm.Removal != null && vm.Removal.WouldBeFatal;
            var text = ShopStrings.RemoveConfirm(Battle.DefaultCardTextSource.GetName(entry.Definition));
            if (fatal) text += "\n" + ShopStrings.FatalConfirm;
            AskConfirm(() => DoRemove(deckIndex), text, fatal);
        }

        private void DoRemove(int deckIndex)
        {
            if (!commands.TryRemoveCard(deckIndex))
            {
                CancelPick();
                Reject(previewRoot);
                return;
            }

            mode = Mode.Browse;
            ClearChildren(modalRoot);
            SetItemsInteractable(true);
            Refresh(false);
            if (!vm.IsOpen)
            {
                StartCoroutine(DeathSequence());
                return;
            }

            ShowToast(ShopStrings.Removed);
        }

        /// <summary>덱 보기: RunProgression 덱을 공용 목록에 넘긴다(묶음·정렬은 패널 도우미). 열린 동안 상점 입력은 잠긴다.</summary>
        private void OnDeckClicked()
        {
            if (mode != Mode.Browse || closed || DeckOpen) return;
            OpenDeckList(ShopStrings.DeckTitle(vm.Deck.Count), null);
        }

        private void OpenDeckList(string title, Action<CardListEntry> onPick)
        {
            // 등급 정렬은 Core 카탈로그 기준 순위(RunProgression.CardGradeRank).
            var entries = CardListPanel.GroupAndSort(vm.Deck.Select(card => new CardListEntry(card)), vm.CardGradeRank);
            // CardListPanel.onPick은 칸 번호(Action<int>, 공용 API 유지). 상점은 그 칸의 항목으로 바꿔 넘긴다.
            Action<int> pickIndex = null;
            if (onPick != null) pickIndex = index => onPick(entries[index]);
            deckPanel = CardListPanel.Open(transform, cam, catalog, CardListPanel.CenterInFront(cam),
                ShopLayout.CameraPitch, title, entries, pickIndex);
        }

        private bool DeckOpen => deckPanel != null && deckPanel.IsOpen;

        /// <summary>체력: 전투와 같은 간판(HealthMeterView)을 상점 전용 자리(ShopLayout.HealthSpot, 좌하단)에 둔다.</summary>
        private void BuildHealth()
        {
            healthMeter = Battle.HealthMeterView.Create(transform, catalog,
                Battle.BattleLayout.OnTable(ShopLayout.HealthSpot, 0.75f), ShopLayout.CameraPitch);
        }

        // ───────────────────────── 갱신 ─────────────────────────

        /// <summary>Core 상태를 다시 읽어 진열·자원·리롤 비용을 새로 그린다.</summary>
        public void Refresh(bool popIn)
        {
            vm = capture();
            ClearChildren(itemsRoot);
            itemViews.Clear();
            hovered = null;

            for (var i = 0; i < vm.DiceItems.Count && i < ShopLayout.DiceSlotCount; i++)
                AddItem(vm.DiceItems[i], ShopLayout.DiceSlotCenter(i), i, popIn);
            for (var i = 0; i < vm.CardItems.Count && i < ShopLayout.CardSlotCount; i++)
                AddItem(vm.CardItems[i], ShopLayout.CardSlotCenter(i), ShopLayout.DiceSlotCount + i, popIn);

            RefreshRemoveSlot();
            healthMeter.Show(vm.Health);
            ShowCost(vm.NextRerollCost);
            ShowPreviewHint();
            ShowFatalHint(null);
            if (leverWarn != null) Destroy(leverWarn.gameObject);
            leverWarn = Empty(leverCostRoot, "LeverWarn");
            if (vm.RerollWouldBeFatal)
            {
                rerollCostText.Label.color = ArtPalette.Blood;
                // 가격 숫자(Blood, 위에서 설정)와 명판 테두리도 Blood로.
                PanelModels.Create(leverWarn, "FatalRim", new Vector2(1.24f, 0.88f), new Vector3(0f, 0f, 0.05f),
                    ArtPalette.Blood, 0.1f);
                AddWarningIcon(leverWarn, new Vector2(-0.85f, 0f));
            }
        }

        private void ShowCost(BigInteger? cost)
        {
            if (cost.HasValue) rerollCostText.Show(cost.Value, 6.6f, ArtPalette.Ink); // 가격 원(지름 0.6, 4.4)과 같은 비율로 명판(지름 0.9)에 맞춤
            else rerollCostText.Label.text = ShopLayout.RerollCostText(null);
        }

        // ───────────────────────── 진열 칸 ─────────────────────────

        private void AddItem(ShopItemView item, Vector2 center, int flatIndex, bool popIn)
        {
            // 발밑 피벗(선반 상면) → 뒤로 기울인 간판(Stand) → 카드 중심 기준 면(Face). 가격 원은 선반 앞 모서리에 눕힌다.
            var root = Empty(itemsRoot, $"Item{flatIndex}", new Vector3(center.x, ShopLayout.SlotShelfTop(flatIndex), center.y));
            var view = new ItemView { Item = item, Root = root, BasePosition = root.localPosition };
            itemViews.Add(view);
            var stand = Empty(root, "Stand");
            stand.localRotation = Quaternion.Euler(ShopLayout.StandLean, 0f, 0f);
            var face = Empty(stand, "Face", new Vector3(0f, ShopLayout.CardHeight * 0.5f, 0f));

            if (item.IsSold)
            {
                BuildSoldSlot(face);
            }
            else
            {
                view.Border = Quad(face, "Border", new Vector2(ShopLayout.CardWidth + 0.14f, ShopLayout.CardHeight + 0.14f),
                    ArtPalette.Candle, new Vector3(0f, 0f, 0.02f)).gameObject;
                view.Border.SetActive(false);

                if (item.Kind == ShopItemKind.Dice) BuildDiceFace(face, item);
                else BuildCardFace(face, item.Card, ShopLayout.CardWidth);

                if (!item.IsAvailable) BuildUnavailableCover(face);
                BuildPriceTag(root, item);

                view.Hotspot = Hit(face, "Hit", new Vector2(ShopLayout.CardWidth, ShopLayout.CardHeight), Vector2.zero);
                view.Hotspot.Interactable = mode == Mode.Browse;
                view.Hotspot.Hover = on => OnItemHover(view, on);
                view.Hotspot.Click = () => OnItemClicked(view);
            }

            if (popIn)
            {
                view.Pop = 0f;
                StartCoroutine(PopIn(view, flatIndex * 0.03f));
            }
        }

        private void BuildSoldSlot(Transform parent)
        {
            Quad(parent, "Hollow", new Vector2(ShopLayout.CardWidth, ShopLayout.CardHeight),
                ArtPalette.Darken(ArtPalette.Soot, 0.4f), new Vector3(0f, 0f, 0.01f));
            Label(parent, "SoldText", ShopStrings.Sold, 0.3f, ArtPalette.BoneDim, Vector2.zero);
        }

        private void BuildUnavailableCover(Transform parent)
        {
            var cover = Quad(parent, "Cover", new Vector2(ShopLayout.CardWidth, ShopLayout.CardHeight),
                new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 170), new Vector3(0f, 0f, -0.04f), true);
            cover.name = "Cover";
            Label(parent, "UnavailableText", ShopStrings.Unavailable, 0.22f, ArtPalette.Bone, new Vector2(0f, 0f), -0.07f);
        }

        private void BuildPriceTag(Transform itemRoot, ShopItemView item)
        {
            // 가격 원: 선반 앞 모서리에 65도로 눕혀 붙인다(앞 모서리가 선반에 닿도록 반지름만큼 띄움).
            var parent = Empty(itemRoot, "Price",
                new Vector3(0f, ShopLayout.PriceDiameter * 0.5f * Mathf.Cos(ShopLayout.PriceTilt * Mathf.Deg2Rad) + 0.02f,
                    -ShopLayout.PriceFrontOffset));
            parent.localRotation = Quaternion.Euler(ShopLayout.PriceTilt, 0f, 0f);
            var offset = Vector3.zero;
            var strongCard = item.Kind == ShopItemKind.Card && item.CardTier == ShopCardTier.Strong;
            if (strongCard)
            {
                // 강한 카드: 가격표 테두리를 Candle로 구분하고 글자 「강함」을 병기한다(§6.6).
                var ring = PrimitiveFactory.Cylinder(parent, "StrongRing", 0.64f, 0.08f,
                    MaterialLibrary.Unlit(ArtPalette.Candle), offset + new Vector3(0f, 0f, 0.012f));
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Label(parent, "StrongText", ShopStrings.Strong, 0.16f, ArtPalette.Candle,
                    new Vector2(0.72f, offset.y), TextZ);
            }

            var fatal = item.WouldBeFatal;
            if (fatal)
            {
                // 사망 경고: 가격표 테두리와 숫자를 Blood로, 옆에 경고 아이콘. 어둡게 하지 않는다(눌러서 실행 가능).
                var blood = PrimitiveFactory.Cylinder(parent, "FatalRing", 0.66f, 0.08f,
                    MaterialLibrary.Unlit(ArtPalette.Blood), offset + new Vector3(0f, 0f, 0.014f));
                blood.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                AddWarningIcon(parent, new Vector2(-0.55f, offset.y));
            }

            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopPriceTag, catalog, offset);
            slot.transform.localScale = new Vector3(ShopLayout.PriceDiameter, ShopLayout.PriceDiameter, 1f);
            var priceColor = fatal ? ArtPalette.Blood : ArtPalette.Ink;
            var price = Label(parent, "Price", "-", 0.3f, priceColor, new Vector2(0f, offset.y), -0.06f);
            if (item.Price.HasValue)
                price.gameObject.AddComponent<BigNumberText>().Show(item.Price.Value, 4.4f, priceColor);
            else
                price.text = ShopLayout.PriceText(null);
        }

        /// <summary>Blood 삼각 + Bone 느낌표(Ui.Icon.Warning). 색만으로 구분하지 않도록 도형과 글자를 함께 쓴다.</summary>
        private void AddWarningIcon(Transform parent, Vector2 position, float size = 0.34f)
        {
            var icon = ArtResolver.CreateSlot(parent, ArtSlotKeys.UiIconWarning, catalog, new Vector3(position.x, position.y, -0.03f));
            icon.transform.localScale = Vector3.one * size;
            Label(parent, "WarnMark", "!", size * 0.7f, ArtPalette.Bone, new Vector2(position.x, position.y - size * 0.05f), -0.06f);
        }

        private void BuildDiceFace(Transform face, ShopItemView item)
        {
            // 내용은 폭 1.5 기준 좌표로 만들고 칸 폭에 맞춰 균등 배율한다.
            var parent = Empty(face, "Content");
            var fit = ShopLayout.CardWidth / 1.5f;
            parent.localScale = new Vector3(fit, fit, 1f);
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopItemCard, catalog);
            slot.transform.localScale = new Vector3(1.5f, 2.1f, 1f);

            var gradeColor = ShopLayout.GradeColor(item.Tier);
            var grade = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopGradeMark, catalog, new Vector3(-0.47f, 0.83f, -0.03f));
            grade.transform.localScale = new Vector3(item.Tier == ShopTier.Special ? 0.52f : 0.4f, 0.3f, 1f);
            var fill = grade.transform.Find("GradeMark/" + ShopPlaceholderArt.FillName);
            if (fill != null) fill.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Unlit(gradeColor);
            // 색만으로 구분하지 않고 글자(C/B/A/S/특수)를 함께 쓴다.
            Label(parent, "Grade", ShopLayout.GradeLetter(item.Tier), 0.17f, ArtPalette.Ink, new Vector2(-0.47f, 0.83f), -0.06f);

            // 긴 이름·효과 문장(영어 포함)이 카드 밖으로 넘치지 않게 폭에 맞춰 줄이거나 줄바꿈한다.
            var nameLabel = Label(parent, "Name", texts.ModificationName(item.ProductId), 0.17f, ArtPalette.Ink, new Vector2(0.2f, 0.83f)); // 위쪽 테두리 몰딩에 가리지 않게 0.05 아래
            FitText(nameLabel, new Vector2(0.75f, 0.3f), 0.8f, 1.7f, false); // 등급 표식(최대 폭 0.52)과 겹치지 않게 오른쪽에서 시작
            var effect = texts.ModificationEffect(item.ProductId);
            var hasEffect = !string.IsNullOrEmpty(effect);
            var effectLabel = Label(parent, "Effect", hasEffect ? effect : ShopStrings.EffectUnknown, 0.13f,
                hasEffect ? ArtPalette.Ink : ArtPalette.Darken(ArtPalette.Ink, 0.4f), new Vector2(0f, 0.3f));
            FitText(effectLabel, new Vector2(1.3f, 0.7f), 0.7f, 1.3f, true);
            BuildDieGlyph(parent, new Vector2(0f, -0.3f));
            Label(parent, "Target", item.AssignedTargetIndex.HasValue ? ShopStrings.DieLabel(item.AssignedTargetIndex.Value) : UiText.Get("shop.choose", "선택"), 0.17f, ArtPalette.Ink, new Vector2(0f, -0.7f));
        }

        /// <summary>글자 상자(월드 단위)에 맞춘다: 자동 크기(min~max 글꼴 크기) + 필요하면 줄바꿈.</summary>
        private static void FitText(TextMeshPro text, Vector2 box, float minSize, float maxSize, bool wrap)
        {
            text.rectTransform.sizeDelta = box;
            text.enableAutoSizing = true;
            text.fontSizeMin = minSize;
            text.fontSizeMax = maxSize;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.alignment = TextAlignmentOptions.Center;
        }

        /// <summary>카드 가운데의 대상 주사위 윤곽: Ink 테두리 사각 + 점 5개. 값을 나타내지 않는 장식이다.</summary>
        private static void BuildDieGlyph(Transform parent, Vector2 center)
        {
            const float size = 0.5f;
            Quad(parent, "DieOutline", new Vector2(size, size), ArtPalette.Ink, new Vector3(center.x, center.y, -0.02f));
            Quad(parent, "DieFace", new Vector2(size - 0.06f, size - 0.06f), ArtPalette.Bone,
                new Vector3(center.x, center.y, -0.025f));
            var d = size * 0.25f;
            foreach (var p in new[] { Vector2.zero, new Vector2(-d, d), new Vector2(d, d), new Vector2(-d, -d), new Vector2(d, -d) })
                Quad(parent, "Pip", new Vector2(0.07f, 0.07f), ArtPalette.Ink,
                    new Vector3(center.x + p.x, center.y + p.y, -0.03f));
        }

        /// <summary>전투 카드 앞면 축소 규격(§6.2). 폭 width에 맞춰 루트 배율을 정하므로 확대 카드에도 쓴다.</summary>
        private GameObject BuildCardFace(Transform parent, CardDefinition card, float width)
        {
            // 전투와 같은 카드 한 장(CardView)을 만들고 폭에 맞춰 균등 축소·확대한다(§6.2, 6.6).
            var root = Empty(parent, "CardFace");
            var scale = width / Battle.CardView.Width;
            root.localScale = new Vector3(scale, scale, 1f);
            var view = Battle.CardView.Create(root, card, null, catalog, cardTexts);
            // 레이캐스트는 ShopHotspot만 보므로 카드 콜라이더가 입력을 가로채지 않는다.
            return root.gameObject;
        }

        // ───────────────────────── 호버·미리보기 ─────────────────────────

        private void OnItemHover(ItemView view, bool on)
        {
            view.Hovered = on;
            if (view.Border != null) view.Border.SetActive(on);
            if (mode != Mode.Browse) return;
            if (on)
            {
                ShowPreviewFor(view.Item);
                ShowFatalHint(view.Item.Fatal);
            }
            else
            {
                ShowPreviewHint();
                ShowFatalHint(null);
            }
        }

        private void OnLeverHover(bool on)
        {
            if (mode != Mode.Browse) return;
            ShowFatalHint(on ? vm.RerollFatal : null);
        }

        /// <summary>
        /// 사망 경고 호버 표시(§6.11): 체력 옆 「체력 현재 → 결제 후」(Blood, 음수는 부호 그대로)와 한 줄 문구.
        /// 값은 Core가 준 결제 후 체력이고 경고가 아니면 비운다.
        /// </summary>
        private void ShowFatalHint(ShopFatalPreview? fatal)
        {
            var show = fatal.HasValue && fatal.Value.WouldBeFatal;
            if (show) healthMeter.ShowPreview(vm.Health, fatal.Value.HealthAfterPayment, true);
            else healthMeter.HidePreview();
            warnBubble.text = show ? ShopStrings.FatalLine : string.Empty;
        }

        private void ShowPreviewHint()
        {
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            // 평소(안내만 있을 때)에는 띠를 숨기고, 호버·선택 모달이 있을 때만 보인다.
            if (previewPanel != null) previewPanel.gameObject.SetActive(mode != Mode.Browse);
        }

        private void ShowPreviewFor(ShopItemView item)
        {
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            var c = ShopLayout.PreviewCenter;
            if (previewPanel != null) previewPanel.gameObject.SetActive(true);

            if (item.Kind == ShopItemKind.Card)
            {
                var e = ShopLayout.EnlargedCardCenter;
                enlargedRoot.localPosition = new Vector3(e.x, e.y, -0.6f);
                // 확대 카드 받침: 카드 뒤의 두께 있는 3D 판(2.3x3.1)
                PanelModels.Create(enlargedRoot, "CardBase", new Vector2(2.3f, 3.1f), new Vector3(0f, 0f, 0.05f),
                    ArtPalette.Soot, 0.1f);
                BuildCardFace(enlargedRoot, item.Card, ShopLayout.EnlargedCardWidth);
                Label(previewRoot, "CardTitle", Battle.DefaultCardTextSource.GetName(item.Card), 0.3f,
                    ArtPalette.Bone, c + new Vector2(0f, 0.2f), -0.02f);
                var tier = item.CardTier == ShopCardTier.Strong ? "  ·  " + ShopStrings.Strong : string.Empty;
                Label(previewRoot, "CardSub", $"{ShopLayout.PriceText(item.Price)}{tier}", 0.2f, ArtPalette.BoneDim,
                    c + new Vector2(0f, -0.3f), -0.02f);
                return;
            }

            var name = texts.ModificationName(item.ProductId);
            if (item.AssignedTargetIndex.HasValue)
            {
                var target = item.AssignedTargetIndex.Value;
                Label(previewRoot, "Title", $"{name}  →  {ShopStrings.DieLabel(target)}", 0.2f, ArtPalette.Bone,
                    c + new Vector2(-1.6f, 0.5f), -0.02f);
                // 개조 후 면은 Core 값(결정적 개조만). null(무작위·면 미선택·자격 없음)이면 현재 줄 + 합계 변화(기대)만.
                ShowFaceRows(c, vm.Dice[target], DiceModification.PreviewFaces(item.ProductId, vm.Dice[target]));
                var info = item.NeedsFaceSelection
                    ? ShopStrings.ChooseFace
                    : item.Options.Count > 0
                        ? $"{ShopStrings.ExpectedChange} {BigNumberFormat.Signed(item.Options[0].ExpectedTotalChange)}"
                        : ShopStrings.Unavailable;
                Label(previewRoot, "Info", info, 0.22f, ArtPalette.Candle, c + new Vector2(3.4f, 0.1f), -0.02f);
                return;
            }

            var targets = item.SelectableTargets;
            for (var i = 0; i < vm.Dice.Count; i++)
            {
                var x = (i - (vm.Dice.Count - 1) * 0.5f) * DiePitch();
                var ok = targets.Contains(i);
                Label(previewRoot, $"DieLabel{i}", ok ? ShopStrings.DieLabel(i) : ShopStrings.DieLabel(i) + " " + ShopStrings.Unavailable,
                    0.17f, ok ? ArtPalette.Bone : ArtPalette.Blood, c + new Vector2(x, 0.52f), -0.02f);
                BuildDieStrip(previewRoot, $"Strip{i}", vm.Dice[i], c + new Vector2(x, -0.12f), DieTile(), null, null);
            }
        }

        /// <summary>
        /// 대상 주사위 면 줄. after가 null이면 「현재 면」 한 줄, 있으면 위 현재·아래 개조 후 두 줄
        /// (변한 칸 Candle 윤곽, 증가 Candle·감소 Blood 화살표). after는 Core 값이며 화면이 만들지 않는다.
        /// </summary>
        private void ShowFaceRows(Vector2 c, SixSidedDie current, SixSidedDie after)
        {
            const float labelX = -4.45f;
            const float stripX = -1.6f;
            if (after == null)
            {
                Label(previewRoot, "CurrentFacesLabel", ShopStrings.CurrentFaces, 0.17f, ArtPalette.BoneDim,
                    c + new Vector2(labelX, -0.2f), -0.02f);
                BuildDieStrip(previewRoot, "Strip", current, c + new Vector2(stripX, -0.2f), 0.7f, null, null);
                return;
            }

            const float tile = 0.4f;
            var upper = c + new Vector2(stripX, 0.12f);
            var lower = c + new Vector2(stripX, -0.5f);
            Label(previewRoot, "CurrentFacesLabel", ShopStrings.CurrentFaces, 0.15f, ArtPalette.BoneDim,
                c + new Vector2(labelX, upper.y - c.y), -0.02f);
            Label(previewRoot, "AfterFacesLabel", ShopStrings.AfterFaces, 0.15f, ArtPalette.Candle,
                c + new Vector2(labelX, lower.y - c.y), -0.02f);
            BuildDieStrip(previewRoot, "Strip", current, upper, tile, null, null);
            BuildDieStrip(previewRoot, "AfterStrip", after, lower, tile, null, null);
            AddChangeMarks(previewRoot, current, after, upper.x, tile, upper.y, lower.y);
        }

        /// <summary>
        /// 변한 칸 표시: 아래(개조 후) 줄 칸에 Candle 윤곽, 두 줄 사이에 증가 Candle ▲ / 감소 Blood ▼.
        /// 면은 항상 오름차순 정렬이라 같은 칸 번호끼리 비교한다(Core가 준 두 주사위 값 그대로, 화면 재계산 없음).
        /// </summary>
        private void AddChangeMarks(Transform parent, SixSidedDie current, SixSidedDie after, float stripX, float tile,
            float upperY, float lowerY)
        {
            var pitch = tile * 1.1f;
            for (var i = 0; i < SixSidedDie.FaceCount; i++)
            {
                var diff = after.Faces[i].CompareTo(current.Faces[i]);
                if (diff == 0) continue;
                var x = stripX + (i - 2.5f) * pitch;
                Quad(parent, $"Changed{i}", Vector2.one * (tile + 0.1f), ArtPalette.Candle, new Vector3(x, lowerY, -0.01f));
                // 두 줄 사이 틈(칸 윤곽 밖)에 놓는다. 틈이 좁으면 칸 윤곽에 묻히므로 줄 간격을 넓게 잡을 것.
                Label(parent, $"Arrow{i}", diff > 0 ? "▲" : "▼", 0.18f,
                    diff > 0 ? ArtPalette.Candle : ArtPalette.Blood, new Vector2(x, (upperY + lowerY) * 0.5f), -0.07f);
            }
        }

        /// <summary>주사위 줄 목록의 가로 간격·칸 크기: 개수가 많아도 미리보기 띠 안에 들어오게 줄인다.</summary>
        private float DiePitch() => Mathf.Min(3.1f, (ShopLayout.PreviewSize.x - 0.4f) / Mathf.Max(1, vm.Dice.Count));

        private float DieTile() => Mathf.Min(0.42f, (DiePitch() - 0.15f) / 6.6f);

        // ───────────────────────── 6면 전개도 ─────────────────────────

        /// <summary>
        /// 주사위 한 개의 6면 줄. 값은 BigNumberText가 그대로 쓴다(0은 Blood 글자 + BoneDim 바탕, A-2).
        /// faceClickable과 onFace가 있으면 각 면이 눌리는 칸이 된다(클릭 불가 면은 어둡게).
        /// </summary>
        private Transform BuildDieStrip(Transform parent, string name, SixSidedDie die, Vector2 center, float tile,
            Func<int, bool> faceClickable, Action<int> onFace, Action<int, bool> onFaceHover = null)
        {
            var root = Empty(parent, name, new Vector3(center.x, center.y, -0.03f)).transform;
            var pitch = tile * 1.1f;
            for (var i = 0; i < SixSidedDie.FaceCount; i++)
            {
                var value = die.Faces[i];
                var zero = value.IsZero;
                var face = Empty(root, $"Face{i}", new Vector3((i - 2.5f) * pitch, 0f, 0f)).transform;
                Quad(face, "Outline", Vector2.one * (tile + 0.04f), ArtPalette.Ink, Vector3.zero);
                Quad(face, "Fill", Vector2.one * tile, zero ? ArtPalette.BoneDim : ArtPalette.Bone, new Vector3(0f, 0f, -0.005f));
                var text = Label(face, "Value", "0", tile, ArtPalette.Ink, Vector2.zero, -0.02f);
                text.gameObject.AddComponent<BigNumberText>().Show(value, tile * 10f, zero ? ArtPalette.Blood : ArtPalette.Ink);

                if (onFace == null) continue;
                var clickable = faceClickable == null || faceClickable(i);
                if (!clickable)
                {
                    Quad(face, "Dim", Vector2.one * (tile + 0.04f), new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 170),
                        new Vector3(0f, 0f, -0.03f), true);
                    continue;
                }

                var border = Quad(face, "Border", Vector2.one * (tile + 0.14f), ArtPalette.Candle, new Vector3(0f, 0f, 0.01f)).gameObject;
                border.SetActive(false);
                var hit = Hit(face, "Hit", Vector2.one * tile, Vector2.zero);
                var captured = i;
                hit.Hover = on =>
                {
                    border.SetActive(on);
                    onFaceHover?.Invoke(captured, on);
                };
                hit.Click = () => onFace(captured);
            }

            return root;
        }

        // ───────────────────────── 클릭: 구매 흐름 ─────────────────────────

        private void OnItemClicked(ItemView view)
        {
            var item = view.Item;
            if (mode != Mode.Browse || closed) return;

            if (item.Kind == ShopItemKind.Card)
            {
                if (!item.IsAvailable)
                {
                    RejectItem(view);
                    return;
                }

                if (item.WouldBeFatal) AskConfirm(() => BuyCard(item, null));
                else BuyCard(item, view);
                return;
            }

            if (!item.IsAvailable || item.SelectableTargets.Count == 0)
            {
                RejectItem(view);
                return;
            }

            if (!item.AssignedTargetIndex.HasValue)
            {
                EnterPickDie(item);
                return;
            }

            var target = item.AssignedTargetIndex.Value;
            if (item.NeedsFaceSelection) EnterPickFace(item, target);
            else TryBuyModification(item, target, null, view);
        }

        private void EnterPickDie(ShopItemView item)
        {
            mode = Mode.PickDie;
            pendingItem = item;
            SetItemsInteractable(false);
            BuildModal(ShopStrings.ChooseDie);

            var targets = item.SelectableTargets;
            var c = ShopLayout.PreviewCenter;
            for (var i = 0; i < vm.Dice.Count; i++)
            {
                var x = (i - (vm.Dice.Count - 1) * 0.5f) * DiePitch();
                var ok = targets.Contains(i);
                Label(previewRoot, $"DieLabel{i}", ShopStrings.DieLabel(i), 0.17f, ok ? ArtPalette.Bone : ArtPalette.Blood,
                    c + new Vector2(x, 0.52f), -0.02f);
                var strip = BuildDieStrip(previewRoot, $"Strip{i}", vm.Dice[i], c + new Vector2(x, -0.12f), DieTile(), null, null);
                if (!ok)
                {
                    Quad(strip, "Dim", new Vector2(2.9f, 0.62f), new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 170),
                        new Vector3(0f, 0f, -0.05f), true);
                    continue;
                }

                var border = Quad(strip, "Border", new Vector2(2.95f, 0.66f), ArtPalette.Candle, new Vector3(0f, 0f, 0.02f)).gameObject;
                border.SetActive(false);
                var hit = Hit(strip, "Hit", new Vector2(2.9f, 0.6f), Vector2.zero);
                var index = i;
                hit.Hover = on => border.SetActive(on);
                hit.Click = () =>
                {
                    if (item.NeedsFaceSelection) EnterPickFace(item, index);
                    else TryBuyModification(item, index, null, null);
                };
            }
        }

        private void EnterPickFace(ShopItemView item, int target)
        {
            mode = Mode.PickFace;
            pendingItem = item;
            pendingTarget = target;
            SetItemsInteractable(false);
            BuildModal($"{ShopStrings.DieLabel(target)} · {ShopStrings.ChooseFace}");

            var faces = item.SelectableFaces(target);
            var c = ShopLayout.PreviewCenter;
            // 면에 올리면 그 면을 고른 경우의 개조 후 면(Core 값)을 아래 줄에 보인다. null(무작위 등)이면 아래 줄 없음.
            const float tile = 0.4f;
            const float upperY = 0.22f;
            const float lowerY = -0.5f;
            const float labelX = -2.5f;
            var die = vm.Dice[target];
            var afterRoot = Empty(previewRoot, "PickAfter");
            Label(previewRoot, "CurrentFacesLabel", ShopStrings.CurrentFaces, 0.15f, ArtPalette.BoneDim,
                c + new Vector2(labelX, upperY), -0.02f);
            BuildDieStrip(previewRoot, "FacePick", die, c + new Vector2(0f, upperY), tile,
                face => faces.Contains(face), face => TryBuyModification(item, target, face, null),
                (face, on) =>
                {
                    ClearChildren(afterRoot);
                    if (!on) return;
                    var after = DiceModification.PreviewFaces(item.ProductId, die, face);
                    if (after == null) return;
                    var lower = c.y + lowerY;
                    Label(afterRoot, "AfterFacesLabel", ShopStrings.AfterFaces, 0.15f, ArtPalette.Candle,
                        new Vector2(c.x + labelX, lower), -0.02f);
                    BuildDieStrip(afterRoot, "AfterStrip", after, new Vector2(c.x, lower), tile, null, null);
                    AddChangeMarks(afterRoot, die, after, c.x, tile, c.y + upperY, lower);
                });
        }

        /// <summary>선택 모드 공통 준비: 미리보기를 비우고 제목·취소 안내를 올리며 진열대를 어둡게 한다.</summary>
        private void BuildModal(string title)
        {
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            ClearChildren(modalRoot);
            if (previewPanel != null) previewPanel.gameObject.SetActive(true);
            Label(previewRoot, "ModalTitle", title, 0.22f, ArtPalette.Candle,
                ShopLayout.PreviewCenter + new Vector2(0f, 0.9f), -0.02f);
            Label(previewRoot, "ModalCancel", ShopStrings.CancelHint, 0.14f, ArtPalette.BoneDim,
                ShopLayout.PreviewCenter + new Vector2(4.6f, 0.9f), -0.02f);
            Quad(modalRoot, "Dim", new Vector2(ShopLayout.TableWidth * 1.1f, 6f),
                new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 150),
                new Vector3(0f, -0.6f, 0.2f), true); // 미리보기 판 뒤(z +)에 깔아 판 위 제목·줄은 어둡히지 않는다.
        }

        private void CancelPick()
        {
            if (mode == Mode.Browse || closed) return;
            mode = Mode.Browse;
            pendingItem = null;
            ClearChildren(modalRoot);
            SetItemsInteractable(true);
            ShowPreviewHint();
        }

        private void BuyCard(ShopItemView item, ItemView view)
        {
            if (commands.TryPurchaseCard(item))
            {
                mode = Mode.Browse;
                ClearChildren(modalRoot);
                SetItemsInteractable(true);
                AfterPurchase();
            }
            else
            {
                CancelPick();
                if (view != null) RejectItem(view);
                else Reject(previewRoot);
            }
        }

        private void TryBuyModification(ShopItemView item, int target, int? face, ItemView view, bool confirmed = false)
        {
            // 결제 후 사망이면 바로 실행하지 않고 확인 간판을 먼저 띄운다(§6.11). 판정은 Core 값(item.Fatal)이다.
            if (item.WouldBeFatal && !confirmed)
            {
                AskConfirm(() => TryBuyModification(item, target, face, null, true));
                return;
            }

            var ok = commands.TryPurchaseModification(item, target, face);
            if (!ok)
            {
                if (mode == Mode.Confirm) CancelPick();
                if (view != null) RejectItem(view);
                else Reject(previewRoot);
                return;
            }

            mode = Mode.Browse;
            pendingItem = null;
            ClearChildren(modalRoot);
            SetItemsInteractable(true);
            AfterPurchase();
        }

        private void AfterPurchase()
        {
            Refresh(false);
            if (!vm.IsOpen)
            {
                StartCoroutine(DeathSequence());
                return;
            }

            ShowToast(ShopStrings.Purchased);
        }

        /// <summary>
        /// 확인 간판(Ui.Warning.Confirm, §6.11): 「사망합니다. 계속할까요?」 + 「계속」(Blood) · 「취소」(Bone).
        /// 계속을 누르면 proceed를 실행하고, 취소·우클릭·Esc는 진열대로 돌아간다.
        /// </summary>
        private void AskConfirm(Action proceed, string message = null, bool warning = true)
        {
            mode = Mode.Confirm;
            SetItemsInteractable(false);
            if (previewPanel != null) previewPanel.gameObject.SetActive(false);
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            ClearChildren(modalRoot);
            Quad(modalRoot, "Dim", new Vector2(ShopLayout.TableWidth * 1.1f, ShopLayout.TableDepth * 1.1f),
                new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 120), new Vector3(0f, 0f, -0.5f), true);
            var sign = ArtResolver.CreateSlot(modalRoot, ArtSlotKeys.UiWarningConfirm, catalog, new Vector3(0f, 0f, -0.8f));
            sign.transform.localScale = new Vector3(4.8f, 3.2f, 1f);
            if (warning) AddWarningIcon(modalRoot, new Vector2(0f, 0.8f), 0.8f);
            var confirmText = Label(modalRoot, "ConfirmText", message ?? ShopStrings.FatalConfirm, 0.28f, ArtPalette.Bone,
                new Vector2(0f, 0.0f), -0.9f);
            if (message != null) FitText(confirmText, new Vector2(4.4f, 1.1f), 1f, 2.8f, true);

            AddConfirmButton("Continue", ShopStrings.Continue, ArtPalette.Blood, ArtPalette.Bone, new Vector2(-1.15f, -0.95f), proceed);
            AddConfirmButton("Cancel", ShopStrings.Cancel, ArtPalette.Bone, ArtPalette.Ink, new Vector2(1.15f, -0.95f), CancelPick);
        }

        private void AddConfirmButton(string name, string text, Color32 fill, Color32 textColor, Vector2 position, Action click)
        {
            // 버튼: 두께 있는 3D 판(PanelModels). 앞면 z=-0.85, 글자는 그 앞.
            PanelModels.Create(modalRoot, name + "Plate", new Vector2(1.9f, 0.7f),
                new Vector3(position.x, position.y, -0.85f), fill, 0.1f);
            Label(modalRoot, name + "Text", text, 0.3f, textColor, position, -0.9f);
            var border = Quad(modalRoot, name + "Border", new Vector2(2.05f, 0.85f), ArtPalette.Candle, new Vector3(position.x, position.y, -0.7f)).gameObject;
            border.SetActive(false);
            var hit = Hit(modalRoot, name + "Hit", new Vector2(1.9f, 0.7f), position);
            hit.Hover = on => border.SetActive(on);
            hit.Click = () => click();
        }

        private IEnumerator DeathSequence()
        {
            // 체력 숫자가 이미 갱신된 뒤 화면 비네트가 Blood로 짙어지고 사망 화면(onLeave)으로 넘어간다.
            closed = true;
            // 단색 덮개 대신 Frame.Vignette와 같은 방사형(가운데 투명, 가장자리 Blood)을 서서히 짙게 한다.
            var vignetteTexture = ProceduralTextures.Vignette(
                new Color32(ArtPalette.Blood.r, ArtPalette.Blood.g, ArtPalette.Blood.b, 230), 128, 0.35f);
            var overlay = PrimitiveFactory.Quad(board, "DeathVignette",
                new Vector2(ShopLayout.TableWidth * 1.2f, ShopLayout.TableDepth * 1.2f),
                MaterialLibrary.Unlit(new Color32(255, 255, 255, 0), vignetteTexture, true), new Vector3(0f, 0f, -2f));
            var renderer = overlay.GetComponent<MeshRenderer>();
            yield return Tween.Run(0.9f, Ease.InOutCubic, t =>
            {
                if (renderer != null)
                    renderer.sharedMaterial = MaterialLibrary.Unlit(new Color32(255, 255, 255, (byte)(255 * t)), vignetteTexture, true);
            });
            onLeave?.Invoke();
        }

        private void OnLeverClicked(bool confirmed)
        {
            if (mode != Mode.Browse && !(confirmed && mode == Mode.Confirm)) return;
            if (closed) return;
            if (vm.RerollWouldBeFatal && !confirmed)
            {
                AskConfirm(() => OnLeverClicked(true));
                return;
            }

            if (mode == Mode.Confirm)
            {
                mode = Mode.Browse;
                ClearChildren(modalRoot);
                SetItemsInteractable(true);
            }

            StartCoroutine(PullLever());
            if (commands.TryReroll())
            {
                Refresh(true);
                if (!vm.IsOpen)
                {
                    StartCoroutine(DeathSequence());
                    return;
                }

                ShowToast(ShopStrings.Rerolled);
            }
            else
            {
                Reject(leverSlot);
            }
        }

        private void OnExitClicked()
        {
            if (mode != Mode.Browse || closed) return;
            closed = true;
            commands.Leave();
            onLeave?.Invoke();
        }

        private void RejectItem(ItemView view)
        {
            StartCoroutine(ShakeItem(view));
            ShowToast(ShopStrings.CannotBuy);
        }

        private void Reject(Transform target)
        {
            if (target != null) StartCoroutine(Tween.Shake(target, 0.08f, 0.3f));
            ShowToast(ShopStrings.CannotBuy);
        }

        private void SetItemsInteractable(bool value)
        {
            foreach (var view in itemViews)
            {
                if (view.Hotspot != null) view.Hotspot.Interactable = value;
            }

            if (leverHotspot != null) leverHotspot.Interactable = value;
            if (exitHotspot != null) exitHotspot.Interactable = value;
            if (removeHotspot != null) removeHotspot.Interactable = value;
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        private void Update()
        {
            AnimateHover(Time.unscaledDeltaTime);
            if (pointer == null || cam == null || closed) return;

            // 덱 목록이 열린 동안 상점 입력은 잠근다(패널이 자기 입력을 처리).
            if (DeckOpen)
            {
                if (hovered != null)
                {
                    hovered.Hover?.Invoke(false);
                    hovered = null;
                }

                deckWasOpen = true;
                return;
            }

            // 목록을 닫은 클릭이 같은 프레임에 뒤의 상점 사물을 누른 것으로 읽히지 않게 한다.
            var skipClick = deckWasOpen;
            deckWasOpen = false;

            var current = PickHotspot();
            if (current != hovered)
            {
                if (hovered != null) hovered.Hover?.Invoke(false);
                hovered = current;
                if (hovered != null) hovered.Hover?.Invoke(true);
            }

            if (skipClick) return;
            if (pointer.PrimaryPressedThisFrame && hovered != null) hovered.Click?.Invoke();
            if (pointer.SecondaryPressedThisFrame || pointer.CancelPressedThisFrame) CancelPick();
        }

        private ShopHotspot PickHotspot()
        {
            var ray = cam.ScreenPointToRay(pointer.ScreenPosition);
            var hits = Physics.RaycastAll(ray, 200f);
            ShopHotspot best = null;
            var bestDistance = float.MaxValue;
            foreach (var hit in hits)
            {
                var spot = hit.collider.GetComponent<ShopHotspot>();
                if (spot == null || !spot.Interactable || hit.distance >= bestDistance) continue;
                best = spot;
                bestDistance = hit.distance;
            }

            return best;
        }

        private void AnimateHover(float dt)
        {
            foreach (var view in itemViews)
            {
                if (view.Root == null) continue;
                view.Hover = Mathf.MoveTowards(view.Hover, view.Hovered ? 1f : 0f, dt * 8f);
                var t = Ease.OutCubic(view.Hover);
                view.Root.localScale = Vector3.one * (Mathf.Max(view.Pop, 0.001f) * (1f + HoverScale * t));
                view.Root.localPosition = view.BasePosition + new Vector3(view.ShakeX, 0f, -HoverLift * t);
            }

            if (leverArm != null && !pulling)
                leverArm.localRotation = Quaternion.identity;
        }

        // ───────────────────────── 연출 ─────────────────────────

        private bool pulling;

        private IEnumerator PullLever()
        {
            if (leverArm == null) yield break;
            pulling = true;
            yield return Tween.Run(0.12f, Ease.OutCubic, t => { if (leverArm != null) leverArm.localRotation = Quaternion.Euler(-50f * t, 0f, 0f); });
            yield return Tween.Run(0.25f, Ease.OutBack, t => { if (leverArm != null) leverArm.localRotation = Quaternion.Euler(-50f * (1f - t), 0f, 0f); });
            pulling = false;
        }

        private IEnumerator PopIn(ItemView view, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            yield return Tween.Run(0.25f, Ease.OutBack, t => view.Pop = t);
            view.Pop = 1f;
        }

        private IEnumerator ShakeItem(ItemView view)
        {
            const int cycles = 4;
            yield return Tween.Run(0.3f, Ease.Linear, t =>
                view.ShakeX = Mathf.Sin(t * cycles * Mathf.PI * 2f) * 0.08f * (1f - t));
            view.ShakeX = 0f;
        }

        private void ShowToast(string message)
        {
            if (toast == null) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toast.text = message;
            toast.color = ArtPalette.Candle;
            // TMP가 잰 글자 크기(폭 한도 안에서 줄바꿈)에 판을 맞춘다. 긴 문구도 판 밖으로 나가지 않는다.
            var preferred = toast.GetPreferredValues(message, ToastMaxWidth, 0f);
            toast.rectTransform.sizeDelta = new Vector2(ToastMaxWidth, preferred.y);
            if (toastPlate != null)
            {
                toastPlate.localScale = new Vector3(Mathf.Max(ToastMinWidth, Mathf.Min(preferred.x, ToastMaxWidth) + ToastPad),
                    Mathf.Max(ToastMinHeight, preferred.y + ToastPad * 0.5f), toastPlate.localScale.z);
                toastPlate.gameObject.SetActive(true);
            }

            toastRoutine = StartCoroutine(FadeToast());
        }

        private IEnumerator FadeToast()
        {
            yield return new WaitForSecondsRealtime(0.9f);
            var color = (Color)ArtPalette.Candle;
            yield return Tween.Run(0.4f, Ease.Linear, t =>
            {
                if (toast != null) toast.color = new Color(color.r, color.g, color.b, 1f - t);
            });
            if (toast != null) toast.text = string.Empty;
            if (toastPlate != null) toastPlate.gameObject.SetActive(false);
        }

        // ───────────────────────── 만들기 헬퍼 ─────────────────────────

        private static Transform Empty(Transform parent, string name, Vector3 localPosition = default) =>
            PrimitiveFactory.Empty(parent, name, localPosition).transform;

        private static TextMeshPro Label(Transform parent, string name, string text, float em, Color color,
            Vector2 localPosition, float z = TextZ)
        {
            // TMP 3D 글자는 글꼴 크기 1 = 세계 높이 0.1 이다. 그래서 em(세계 높이)에 10을 곱한다.
            return PrimitiveFactory.Text(parent, name, text, em * 10f, color, new Vector3(localPosition.x, localPosition.y, z), true);
        }

        private static Transform Quad(Transform parent, string name, Vector2 size, Color32 color, Vector3 localPosition,
            bool transparent = false)
        {
            return PrimitiveFactory.Quad(parent, name, size, MaterialLibrary.Unlit(color, null, transparent), localPosition).transform;
        }

        private static ShopHotspot Hit(Transform parent, string name, Vector2 size, Vector2 localPosition)
        {
            var go = PrimitiveFactory.Empty(parent, name, new Vector3(localPosition.x, localPosition.y, 0f));
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x, size.y, 0.3f);
            return go.AddComponent<ShopHotspot>();
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }
}
