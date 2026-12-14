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
    /// 좌표계: 보드(가로 16 × 세로 9)를 카메라를 마주 보게 기울여 세우고, 글자·사물은 보드 로컬 평면에 둔다(-z가 보는 쪽).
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

        private const float BoardDistance = 15.5f;
        private const float HoverScale = 0.12f;
        private const float HoverLift = 0.35f;
        private const float TextZ = -0.05f;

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
        private Transform enlargedRoot;
        private Transform modalRoot;
        private BigNumberText healthText;
        private BigNumberText rerollCostText;
        private Transform leverArm;
        private Transform leverSlot;
        private TextMeshPro toast;
        private Transform leverWarn;
        private TextMeshPro healthPreview;
        private TextMeshPro warnBubble;
        private Coroutine toastRoutine;
        private ShopHotspot leverHotspot;
        private ShopHotspot exitHotspot;
        private ShopHotspot hovered;
        private readonly List<ItemView> itemViews = new List<ItemView>();

        private void Awake()
        {
            MaterialLibrary.Configure(catalog);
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

        // ───────────────────────── 무대(카메라·조명·보드) ─────────────────────────

        private void BuildStage()
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ArtPalette.Void;
            CameraPose.Orbit(Vector3.zero, BoardDistance, CameraPose.ShopPitch).ApplyTo(cam);

            var lightGo = new GameObject("ShopLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(CameraPose.ShopPitch + 8f, 6f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.86f, 0.66f);
            light.intensity = 1.1f;

            board = new GameObject("Board").transform;
            board.SetParent(transform, false);
            board.localRotation = Quaternion.Euler(CameraPose.ShopPitch, 0f, 0f);
            itemsRoot = Empty(board, "Items");
            previewRoot = Empty(board, "Preview");
            enlargedRoot = Empty(board, "EnlargedCard");
            modalRoot = Empty(board, "Modal");
        }

        private void BuildStatic()
        {
            // 천(보드 뒤) · 비네트(보드 앞)
            var cloth = ArtResolver.CreateSlot(board, ArtSlotKeys.TableCloth, catalog, new Vector3(0f, 0f, 0.4f));
            cloth.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            cloth.transform.localScale = new Vector3(ShopLayout.BoardWidth * 1.5f, 1f, ShopLayout.BoardHeight * 1.5f);
            var vignette = ArtResolver.CreateSlot(board, ArtSlotKeys.FrameVignette, catalog, new Vector3(0f, 0f, -1.5f));
            vignette.transform.localScale = new Vector3(ShopLayout.BoardWidth * 1.3f, ShopLayout.BoardHeight * 1.3f, 1f);

            // 천막 지붕
            var canopy = ArtResolver.CreateSlot(board, ArtSlotKeys.ShopCanopy, catalog,
                new Vector3(ShopLayout.CanopyCenter.x, ShopLayout.CanopyCenter.y, 0.1f));
            canopy.transform.localScale = new Vector3(ShopLayout.CanopySize.x, ShopLayout.CanopySize.y, 1f);

            // 선반 두 줄과 줄 이름 간판
            AddShelf(ShopLayout.DiceRowY, ShopLayout.SlotPitch * ShopLayout.DiceSlotCount + 0.3f);
            AddShelf(ShopLayout.CardRowY, ShopLayout.SlotPitch * ShopLayout.CardSlotCount + 0.3f);
            AddSign(ShopLayout.DiceRowSignCenter, ShopLayout.RowSignSize, ArtSlotKeys.ShopRowSign, ShopStrings.DiceRow);
            AddSign(ShopLayout.CardRowSignCenter, ShopLayout.RowSignSize, ArtSlotKeys.ShopRowSign, ShopStrings.CardRow);

            // 미리보기 띠 바탕
            var panel = Empty(board, "PreviewPanel");
            Quad(panel, "Frame", ShopLayout.PreviewSize + new Vector2(0.1f, 0.1f), ArtPalette.Mustard,
                new Vector3(ShopLayout.PreviewCenter.x, ShopLayout.PreviewCenter.y, 0.08f));
            Quad(panel, "Fill", ShopLayout.PreviewSize, ArtPalette.Darken(ArtPalette.Rail, 0.35f),
                new Vector3(ShopLayout.PreviewCenter.x, ShopLayout.PreviewCenter.y, 0.07f));

            BuildLever();
            BuildExit();
            BuildHealth();

            toast = PrimitiveFactory.Text(board, "Toast", string.Empty, 2.2f, ArtPalette.Candle,
                new Vector3(5.2f, -3.95f, TextZ), true);
            // 사망 경고(§6.11): 체력 옆 「현재 → 결제 후」와 호버 말풍선 한 줄. 평소엔 비어 있다.
            healthPreview = Label(board, "HealthPreview", string.Empty, 0.2f, ArtPalette.Blood,
                new Vector2(ShopLayout.HealthCenter.x, -3.45f));
            warnBubble = Label(board, "WarnBubble", string.Empty, 0.18f, ArtPalette.Blood, new Vector2(0.9f, -3.95f));
        }

        private void AddShelf(float rowY, float width)
        {
            var shelf = ArtResolver.CreateSlot(board, ArtSlotKeys.ShopShelf, catalog, new Vector3(0f, rowY - 0.15f, 0.06f));
            shelf.transform.localScale = new Vector3(width, ShopLayout.CardHeight + 0.7f, 1f);
        }

        private void AddSign(Vector2 center, Vector2 size, string key, string label)
        {
            var slot = ArtResolver.CreateSlot(board, key, catalog, new Vector3(center.x, center.y, 0f));
            slot.transform.localScale = new Vector3(size.x, size.y, 1f);
            Label(board, "SignText", label, 0.2f, ArtPalette.Bone, center);
        }

        private void BuildLever()
        {
            var c = ShopLayout.LeverCenter;
            var slot = ArtResolver.CreateSlot(board, ArtSlotKeys.ShopRerollLever, catalog, new Vector3(c.x, c.y, 0f));
            slot.transform.localScale = Vector3.one * 1.7f;
            leverSlot = slot.transform;
            leverArm = slot.transform.Find("RerollLever/" + ShopPlaceholderArt.ArmName);
            Label(board, "LeverLabel", ShopStrings.Reroll, 0.2f, ArtPalette.Bone, new Vector2(c.x, c.y + 1.25f));
            var cost = Label(board, "LeverCost", "-", 0.3f, ArtPalette.Candle, new Vector2(c.x, c.y - 1.15f));
            rerollCostText = cost.gameObject.AddComponent<BigNumberText>();

            leverHotspot = Hit(board, "LeverHit", new Vector2(1.3f, 2.1f), new Vector2(c.x, c.y + 0.1f));
            leverHotspot.Click = () => OnLeverClicked(false);
            leverHotspot.Hover = OnLeverHover;
        }

        private void BuildExit()
        {
            var c = ShopLayout.ExitCenter;
            var slot = ArtResolver.CreateSlot(board, ArtSlotKeys.ShopExitSign, catalog, new Vector3(c.x, c.y, 0f));
            slot.transform.localScale = new Vector3(1.9f, 0.62f, 1f);
            // 왼쪽을 가리키는 화살표(회전한 직육면체 두 개 + 가로 막대)
            var arrow = Empty(board, "ExitArrow");
            var mat = MaterialLibrary.Unlit(ArtPalette.Bone);
            var ax = c.x - 0.62f;
            var bar = PrimitiveFactory.Cube(arrow, "Bar", new Vector3(0.32f, 0.06f, 0.01f), mat, new Vector3(ax + 0.08f, c.y, -0.03f));
            var up = PrimitiveFactory.Cube(arrow, "Up", new Vector3(0.2f, 0.06f, 0.01f), mat, new Vector3(ax - 0.04f, c.y + 0.07f, -0.03f));
            up.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var down = PrimitiveFactory.Cube(arrow, "Down", new Vector3(0.2f, 0.06f, 0.01f), mat, new Vector3(ax - 0.04f, c.y - 0.07f, -0.03f));
            down.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            Label(board, "ExitText", ShopStrings.Exit, 0.24f, ArtPalette.Bone, new Vector2(c.x + 0.25f, c.y));

            exitHotspot = Hit(board, "ExitHit", new Vector2(1.9f, 0.62f), c);
            exitHotspot.Click = OnExitClicked;
        }

        private void BuildHealth()
        {
            var c = ShopLayout.HealthCenter;
            Quad(board, "HealthFrame", new Vector2(3.1f, 0.78f), ArtPalette.Mustard, new Vector3(c.x, c.y, 0.02f));
            Quad(board, "HealthFill", new Vector2(3.0f, 0.68f), ArtPalette.Rail, new Vector3(c.x, c.y, 0.01f));
            // 체력은 임시 이름 「칩」을 쓰지 않고 전투와 같은 「체력」 표기를 쓴다.
            Label(board, "HealthLabel", ShopStrings.Health, 0.22f, ArtPalette.Bone, new Vector2(c.x - 0.95f, c.y));
            var value = Label(board, "HealthValue", "0", 0.4f, ArtPalette.Candle, new Vector2(c.x + 0.6f, c.y));
            healthText = value.gameObject.AddComponent<BigNumberText>();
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

            healthText.Show(vm.Health, 4f, ArtPalette.Candle);
            ShowCost(vm.NextRerollCost);
            ShowPreviewHint();
            ShowFatalHint(null);
            if (leverWarn != null) Destroy(leverWarn.gameObject);
            leverWarn = Empty(board, "LeverWarn");
            if (vm.RerollWouldBeFatal)
            {
                rerollCostText.Label.color = ArtPalette.Blood;
                AddWarningIcon(leverWarn, new Vector2(ShopLayout.LeverCenter.x - 0.6f, ShopLayout.LeverCenter.y - 1.15f));
            }
        }

        private void ShowCost(BigInteger? cost)
        {
            if (cost.HasValue) rerollCostText.Show(cost.Value, 3.4f, ArtPalette.Candle);
            else rerollCostText.Label.text = ShopLayout.RerollCostText(null);
        }

        // ───────────────────────── 진열 칸 ─────────────────────────

        private void AddItem(ShopItemView item, Vector2 center, int flatIndex, bool popIn)
        {
            var root = Empty(itemsRoot, $"Item{flatIndex}", new Vector3(center.x, center.y, 0f));
            var view = new ItemView { Item = item, Root = root.transform, BasePosition = root.transform.localPosition };
            itemViews.Add(view);

            if (item.IsSold)
            {
                BuildSoldSlot(root.transform);
            }
            else
            {
                view.Border = Quad(root.transform, "Border", new Vector2(ShopLayout.CardWidth + 0.14f, ShopLayout.CardHeight + 0.14f),
                    ArtPalette.Candle, new Vector3(0f, 0f, 0.02f)).gameObject;
                view.Border.SetActive(false);

                if (item.Kind == ShopItemKind.Dice) BuildDiceFace(root.transform, item);
                else BuildCardFace(root.transform, item.Card, ShopLayout.CardWidth);

                if (!item.IsAvailable) BuildUnavailableCover(root.transform);
                BuildPriceTag(root.transform, item);

                view.Hotspot = Hit(root.transform, "Hit", new Vector2(ShopLayout.CardWidth, ShopLayout.CardHeight), Vector2.zero);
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

        private void BuildPriceTag(Transform parent, ShopItemView item)
        {
            var offset = new Vector3(0f, ShopLayout.PriceTagOffsetY, 0f);
            var strongCard = item.Kind == ShopItemKind.Card && item.CardTier == ShopCardTier.Strong;
            if (strongCard)
            {
                // 강한 카드: 가격표 테두리를 Candle로 구분하고 글자 「강함」을 병기한다(§6.6).
                var ring = PrimitiveFactory.Cylinder(parent, "StrongRing", 0.64f, 0.02f,
                    MaterialLibrary.Unlit(ArtPalette.Candle), offset + new Vector3(0f, 0f, 0.01f));
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Label(parent, "StrongText", ShopStrings.Strong, 0.16f, ArtPalette.Candle,
                    new Vector2(0.72f, offset.y), TextZ);
            }

            var fatal = item.WouldBeFatal;
            if (fatal)
            {
                // 사망 경고: 가격표 테두리와 숫자를 Blood로, 옆에 경고 아이콘. 어둡게 하지 않는다(눌러서 실행 가능).
                var blood = PrimitiveFactory.Cylinder(parent, "FatalRing", 0.66f, 0.02f,
                    MaterialLibrary.Unlit(ArtPalette.Blood), offset + new Vector3(0f, 0f, 0.012f));
                blood.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                AddWarningIcon(parent, new Vector2(-0.55f, offset.y));
            }

            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopPriceTag, catalog, offset);
            slot.transform.localScale = new Vector3(0.56f, 0.56f, 1f);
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

        private void BuildDiceFace(Transform parent, ShopItemView item)
        {
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopItemCard, catalog);
            slot.transform.localScale = new Vector3(ShopLayout.CardWidth, ShopLayout.CardHeight, 1f);

            var gradeColor = ShopLayout.GradeColor(item.Tier);
            var grade = ArtResolver.CreateSlot(parent, ArtSlotKeys.ShopGradeMark, catalog, new Vector3(-0.47f, 0.88f, -0.03f));
            grade.transform.localScale = new Vector3(item.Tier == ShopTier.Special ? 0.52f : 0.4f, 0.3f, 1f);
            var fill = grade.transform.Find("GradeMark/" + ShopPlaceholderArt.FillName);
            if (fill != null) fill.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Unlit(gradeColor);
            // 색만으로 구분하지 않고 글자(C/B/A/S/특수)를 함께 쓴다.
            Label(parent, "Grade", ShopLayout.GradeLetter(item.Tier), 0.17f, ArtPalette.Ink, new Vector2(-0.47f, 0.88f), -0.06f);

            Label(parent, "Name", texts.ModificationName(item.ProductId), 0.17f, ArtPalette.Ink, new Vector2(0.12f, 0.88f));
            var effect = texts.ModificationEffect(item.ProductId);
            if (!string.IsNullOrEmpty(effect))
                Label(parent, "Effect", effect, 0.13f, ArtPalette.Ink, new Vector2(0f, 0.15f));
            Label(parent, "Target", item.AssignedTargetIndex.HasValue ? ShopStrings.DieLabel(item.AssignedTargetIndex.Value) : UiText.Get("shop.choose", "선택"), 0.17f, ArtPalette.Ink, new Vector2(0f, -0.82f));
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
            healthPreview.text = show
                ? $"{ShopStrings.Health} {BigNumberFormat.ToText(vm.Health)} → {BigNumberFormat.ToText(fatal.Value.HealthAfterPayment)}"
                : string.Empty;
            warnBubble.text = show ? ShopStrings.FatalLine : string.Empty;
        }

        private void ShowPreviewHint()
        {
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            if (mode != Mode.Browse) return;
            Label(previewRoot, "Hint", ShopStrings.PreviewHint, 0.24f, ArtPalette.BoneDim,
                ShopLayout.PreviewCenter, -0.02f);
        }

        private void ShowPreviewFor(ShopItemView item)
        {
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            var c = ShopLayout.PreviewCenter;

            if (item.Kind == ShopItemKind.Card)
            {
                var e = ShopLayout.EnlargedCardCenter;
                enlargedRoot.localPosition = new Vector3(e.x, e.y, -0.6f);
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
                    c + new Vector2(-3.4f, 0.5f), -0.02f);
                BuildDieStrip(previewRoot, "Strip", vm.Dice[target], c + new Vector2(-3.4f, -0.2f), 0.8f, null, null);
                var info = item.NeedsFaceSelection
                    ? ShopStrings.ChooseFace
                    : item.Options.Count > 0
                        ? $"{ShopStrings.ExpectedChange} {BigNumberFormat.Signed(item.Options[0].ExpectedTotalChange)}"
                        : ShopStrings.Unavailable;
                Label(previewRoot, "Info", info, 0.22f, ArtPalette.Candle, c + new Vector2(3.0f, 0.1f), -0.02f);
                return;
            }

            var targets = item.SelectableTargets;
            for (var i = 0; i < vm.Dice.Count; i++)
            {
                var x = (i - (vm.Dice.Count - 1) * 0.5f) * 3.1f;
                var ok = targets.Contains(i);
                Label(previewRoot, $"DieLabel{i}", ok ? ShopStrings.DieLabel(i) : ShopStrings.DieLabel(i) + " " + ShopStrings.Unavailable,
                    0.17f, ok ? ArtPalette.Bone : ArtPalette.Blood, c + new Vector2(x, 0.52f), -0.02f);
                BuildDieStrip(previewRoot, $"Strip{i}", vm.Dice[i], c + new Vector2(x, -0.12f), 0.42f, null, null);
            }
        }

        // ───────────────────────── 6면 전개도 ─────────────────────────

        /// <summary>
        /// 주사위 한 개의 6면 줄. 값은 BigNumberText가 그대로 쓴다(0은 Blood 글자 + BoneDim 바탕, A-2).
        /// faceClickable과 onFace가 있으면 각 면이 눌리는 칸이 된다(클릭 불가 면은 어둡게).
        /// </summary>
        private Transform BuildDieStrip(Transform parent, string name, SixSidedDie die, Vector2 center, float tile,
            Func<int, bool> faceClickable, Action<int> onFace)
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
                hit.Hover = on => border.SetActive(on);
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
                var x = (i - (vm.Dice.Count - 1) * 0.5f) * 3.1f;
                var ok = targets.Contains(i);
                Label(previewRoot, $"DieLabel{i}", ShopStrings.DieLabel(i), 0.17f, ok ? ArtPalette.Bone : ArtPalette.Blood,
                    c + new Vector2(x, 0.52f), -0.02f);
                var strip = BuildDieStrip(previewRoot, $"Strip{i}", vm.Dice[i], c + new Vector2(x, -0.12f), 0.42f, null, null);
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
            BuildDieStrip(previewRoot, "FacePick", vm.Dice[target], c + new Vector2(0f, -0.2f), 0.8f,
                face => faces.Contains(face), face => TryBuyModification(item, target, face, null));
        }

        /// <summary>선택 모드 공통 준비: 미리보기를 비우고 제목·취소 안내를 올리며 진열대를 어둡게 한다.</summary>
        private void BuildModal(string title)
        {
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            ClearChildren(modalRoot);
            Label(previewRoot, "ModalTitle", title, 0.22f, ArtPalette.Candle,
                ShopLayout.PreviewCenter + new Vector2(0f, 0.9f), -0.02f);
            Label(previewRoot, "ModalCancel", ShopStrings.CancelHint, 0.14f, ArtPalette.BoneDim,
                ShopLayout.PreviewCenter + new Vector2(4.6f, 0.9f), -0.02f);
            Quad(modalRoot, "Dim", new Vector2(ShopLayout.BoardWidth, 5.6f),
                new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 150),
                new Vector3(0f, -0.6f, -0.2f), true);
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
        private void AskConfirm(Action proceed)
        {
            mode = Mode.Confirm;
            SetItemsInteractable(false);
            ClearChildren(previewRoot);
            ClearChildren(enlargedRoot);
            ClearChildren(modalRoot);
            Quad(modalRoot, "Dim", new Vector2(ShopLayout.BoardWidth, ShopLayout.BoardHeight),
                new Color32(ArtPalette.Void.r, ArtPalette.Void.g, ArtPalette.Void.b, 120), new Vector3(0f, 0f, -0.5f), true);
            var sign = ArtResolver.CreateSlot(modalRoot, ArtSlotKeys.UiWarningConfirm, catalog, new Vector3(0f, 0f, -0.8f));
            sign.transform.localScale = new Vector3(4.8f, 3.2f, 1f);
            AddWarningIcon(modalRoot, new Vector2(0f, 0.8f), 0.8f);
            Label(modalRoot, "ConfirmText", ShopStrings.FatalConfirm, 0.28f, ArtPalette.Bone, new Vector2(0f, 0.0f), -0.9f);

            AddConfirmButton("Continue", ShopStrings.Continue, ArtPalette.Blood, ArtPalette.Bone, new Vector2(-1.15f, -0.95f), proceed);
            AddConfirmButton("Cancel", ShopStrings.Cancel, ArtPalette.Bone, ArtPalette.Ink, new Vector2(1.15f, -0.95f), CancelPick);
        }

        private void AddConfirmButton(string name, string text, Color32 fill, Color32 textColor, Vector2 position, Action click)
        {
            var frame = Quad(modalRoot, name + "Frame", new Vector2(1.9f, 0.7f), ArtPalette.Ink, new Vector3(position.x, position.y, -0.85f));
            Quad(frame, "Fill", new Vector2(0.94f, 0.88f), fill, new Vector3(0f, 0f, -0.01f));
            Label(modalRoot, name + "Text", text, 0.3f, textColor, position, -0.9f);
            var border = Quad(modalRoot, name + "Border", new Vector2(2.05f, 0.85f), ArtPalette.Candle, new Vector3(position.x, position.y, -0.84f)).gameObject;
            border.SetActive(false);
            var hit = Hit(modalRoot, name + "Hit", new Vector2(1.9f, 0.7f), position);
            hit.Hover = on => border.SetActive(on);
            hit.Click = () => click();
        }

        private IEnumerator DeathSequence()
        {
            // 체력 숫자가 이미 갱신된 뒤 화면 비네트가 Blood로 짙어지고 사망 화면(onLeave)으로 넘어간다.
            closed = true;
            var overlay = Quad(board, "DeathVignette", new Vector2(ShopLayout.BoardWidth * 1.4f, ShopLayout.BoardHeight * 1.4f),
                new Color32(ArtPalette.Blood.r, ArtPalette.Blood.g, ArtPalette.Blood.b, 0), new Vector3(0f, 0f, -2f), true);
            var renderer = overlay.GetComponent<MeshRenderer>();
            yield return Tween.Run(0.9f, Ease.InOutCubic, t =>
            {
                if (renderer != null)
                    renderer.sharedMaterial = MaterialLibrary.Unlit(
                        new Color32(ArtPalette.Blood.r, ArtPalette.Blood.g, ArtPalette.Blood.b, (byte)(200 * t)), null, true);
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
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        private void Update()
        {
            AnimateHover(Time.unscaledDeltaTime);
            if (pointer == null || cam == null || closed) return;

            var current = PickHotspot();
            if (current != hovered)
            {
                if (hovered != null) hovered.Hover?.Invoke(false);
                hovered = current;
                if (hovered != null) hovered.Hover?.Invoke(true);
            }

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
                view.Root.localPosition = view.BasePosition + new Vector3(view.ShakeX, 0.06f * t, -HoverLift * t);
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
