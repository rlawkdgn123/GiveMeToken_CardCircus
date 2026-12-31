using System;
using System.Collections;
using System.Collections.Generic;
using Game.Data.Simulation;
using Game.Presentation.Art;
using Game.Presentation.Battle;
using Game.Presentation.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Title
{
    /// <summary>임시 타이틀 메뉴 항목(사용자 지시 2026-12-16). 이어하기·설정·크레딧은 만들지 않는다.</summary>
    public enum TitleMenu
    {
        NewGame,
        BattleOnly,
        ShopOnly,
        EventBattle,
        Quit
    }

    /// <summary>
    /// 임시 타이틀(ART_BIBLE §6.7.2): 서커스 테이블 안쪽에 세운 제목 명판(Ui.Title 슬롯) + 앞쪽 가로 한 줄 메뉴 탭.
    /// 탭은 마우스를 올리면 0.12초 들리고, 누르면 눌렸다가 카메라가 앞으로 나아가며 Void 페이드아웃 → 콜백.
    /// 런 생성·씬 로드·게임 종료는 화면이 하지 않는다(프로그래밍 RunSceneFlow가 콜백을 받아 처리).
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        private const float TableWidth = 18f;
        private const float TableDepth = 11f;
        private const float CameraDistance = 15f;
        private const float PushDistance = 10.5f;
        private const float FadeSeconds = 0.5f;
        private const float LiftSeconds = 0.12f;
        private const float LiftHeight = 0.12f;
        private const float TabWidth = 2.5f;
        private const float TabHeight = 0.8f;
        private const float TabGap = 0.3f;

        private static readonly Vector3 Target = new Vector3(0f, 0.6f, 0.4f);
        private static readonly Vector3 PlateSpot = new Vector3(0f, 2.3f, 2.6f);
        private static readonly Vector2 PlateSize = new Vector2(7.6f, 1.9f); // Ui.Title 4:1
        private static readonly TitleMenu[] Menu =
            { TitleMenu.NewGame, TitleMenu.BattleOnly, TitleMenu.ShopOnly, TitleMenu.EventBattle, TitleMenu.Quit };

        [SerializeField] private ArtSlotCatalog catalog;
        [SerializeField] private Camera targetCamera;

        private Camera cam;
        private Action<TitleMenu> onSelect;
        private bool busy;
        private Renderer fadeRenderer;
        private MaterialPropertyBlock fadeBlock;

        private readonly Dictionary<Collider, int> tabHits = new Dictionary<Collider, int>();
        private readonly List<Transform> tabs = new List<Transform>();
        private readonly List<Vector3> tabHomes = new List<Vector3>();
        private readonly List<Coroutine> tabMotions = new List<Coroutine>();
        private int hovered = -1;
        private static readonly string[] DiceSets = { "basic", "gamble", "stable" };
        private static readonly string[] DiceLabels = { "기본형", "도박형", "안정형" };
        private readonly List<GameObject> diceMarks = new List<GameObject>();
        private int selectedDice;
        public string SelectedDiceSet => DiceSets[selectedDice];

        private void Awake()
        {
            MaterialLibrary.Configure(catalog);
            BattleTableArt.RegisterAll();
            BattleDiceArt.RegisterAll(); // 시작 주사위 견본이 전투 주사위 모형을 쓴다
            ArtResolver.RegisterPlaceholderIfAbsent(ArtSlotKeys.UiTitle, BuildTitlePlaceholder);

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
            BuildPlate();
            BuildTabs();
            BuildDiceSets();
            SettingsOverlay.LanguageChanged += Relabel;
            Relabel();

            SetFade(1f);
            StartCoroutine(Tween.Run(FadeSeconds, Ease.Linear, t => SetFade(1f - t)));
        }

        /// <summary>씬 흐름이 부른다. onMenuSelected는 탭을 눌러 페이드아웃이 끝난 뒤 한 번 불린다.</summary>
        public void Initialize(Action<TitleMenu> onMenuSelected)
        {
            onSelect = onMenuSelected;
        }

        private void Update()
        {
            if(SettingsOverlay.Blocked)return;
            if (busy) return;
            var mouse = Mouse.current;
            if (mouse == null) return;

            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var index = Physics.Raycast(ray, out var hit, 200f) && tabHits.TryGetValue(hit.collider, out var found) ? found : -1;
            if (index != hovered)
            {
                if (hovered >= 0) MoveTab(hovered, 0f, LiftSeconds);
                hovered = index;
                if (hovered >= 0) MoveTab(hovered, LiftHeight, LiftSeconds);
            }

            if (index < 0 || !mouse.leftButton.wasPressedThisFrame) return;
            if (index < Menu.Length)
            {
                StartCoroutine(Choose(index));
                return;
            }

            diceMarks[selectedDice].SetActive(false);
            selectedDice = index - Menu.Length;
            diceMarks[selectedDice].SetActive(true);
        }

        // ───────────────────────── 배치 ─────────────────────────

        /// <summary>제목 명판: 테이블 먼 쪽에 받침으로 세우고 pitch 절반만 뒤로 기울인다(스탠디·간판 원칙).</summary>
        private void BuildPlate()
        {
            var slot = ArtResolver.CreateSlot(transform, ArtSlotKeys.UiTitle, catalog);
            slot.transform.SetPositionAndRotation(PlateSpot, Quaternion.Euler(CameraPose.SelectPitch * 0.5f, 0f, 0f));
            PanelModels.AddTableStand(slot);

            var note = PrimitiveFactory.Text(transform, "TempNote", UiText.Get("title.note", "임시 타이틀 · 시험용 메뉴"), 1.8f,
                ArtPalette.BoneDim, new Vector3(0f, 0.12f, -4.0f));
            note.transform.rotation = Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f);
        }

        /// <summary>Ui.Title 임시 생성기: Soot 명판 + 큰 Mustard 제목 글자(문자열 표 title.name, 코드에 박지 않음).</summary>
        private static GameObject BuildTitlePlaceholder(ArtSlot slot)
        {
            var root = PrimitiveFactory.Empty(slot.transform, "TitlePlate");
            PanelModels.Create(root.transform, "Board", PlateSize, new Vector3(0f, 0f, 0.02f), ArtPalette.Soot, 0.14f);
            var title = PrimitiveFactory.Text(root.transform, "Name", UiText.Get("title.name", "Cardice Circus"), 9f, ArtPalette.Mustard,
                new Vector3(0f, 0f, -0.03f), true);
            title.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            title.rectTransform.sizeDelta = new Vector2(PlateSize.x - 0.7f, PlateSize.y - 0.4f);
            title.enableAutoSizing = true; // 제목은 미확정이라 길이가 바뀌어도 명판 안에 들게
            title.fontSizeMin = 4f;
            title.fontSizeMax = 9f;
            return root;
        }

        /// <summary>메뉴 탭: 테이블 앞쪽 가로 한 줄, 카드처럼 pitch 절반 기울여 세운다.</summary>
        private void BuildTabs()
        {
            for (var i = 0; i < Menu.Length; i++)
            {
                var x = (i - (Menu.Length - 1) * 0.5f) * (TabWidth + TabGap);
                var home = new Vector3(x, TabHeight * 0.5f + 0.15f, -2.35f);
                var tab = PrimitiveFactory.Empty(transform, $"Tab{Menu[i]}").transform;
                tab.SetPositionAndRotation(home, Quaternion.Euler(CameraPose.SelectPitch * 0.5f, 0f, 0f));
                var quit = Menu[i] == TitleMenu.Quit;
                var board = PanelModels.Create(tab, "Board", new Vector2(TabWidth, TabHeight), new Vector3(0f, 0f, 0.02f),
                    quit ? ArtPalette.Soot : ArtPalette.Rail, 0.1f);
                tabHits[board.AddComponent<BoxCollider>()] = i; // 간판 루트 localScale이 크기라 단위 상자가 간판을 덮는다
                PrimitiveFactory.Text(tab, "Label", Label(Menu[i]), 2.6f, quit ? ArtPalette.Bone : ArtPalette.Mustard,
                    new Vector3(0f, 0f, -0.03f), true);
                tabs.Add(tab);
                tabHomes.Add(home);
                tabMotions.Add(null);
            }
        }

        private void OnDestroy() => SettingsOverlay.LanguageChanged -= Relabel;

        private void Relabel()
        {
            bool en = SettingsOverlay.English;
            string[] menu = { "New game", "Battle", "Shop", "Event", "Quit" };
            string[] sets = { "Basic", "Gamble", "Stable" };
            for (int i=0; i<tabs.Count; i++)
            {
                var text = tabs[i].Find("Label").GetComponent<TMPro.TMP_Text>();
                text.text = i<Menu.Length ? (en ? menu[i] : Label(Menu[i]))
                    : (en ? sets[i-Menu.Length] : DiceLabels[i-Menu.Length]);
            }
            transform.Find("DiceChoice").GetComponent<TMPro.TMP_Text>().text = en ? "Starting dice" : "시작 주사위";
            var note = transform.Find("TempNote");
            if(note!=null) note.GetComponent<TMPro.TMP_Text>().text = en ? "Playtest menu" : UiText.Get("title.note","임시 타이틀 · 시험용 메뉴");
        }

        private void BuildDiceSets()
        {
            var data = SimulationDataLoader.LoadDefault();
            var rotation = Quaternion.Euler(CameraPose.SelectPitch, 0f, 0f);
            var caption = PrimitiveFactory.Text(transform, "DiceChoice", "시작 주사위", 2.15f,
                ArtPalette.Bone, new Vector3(-6.35f, 0.3f, 0.85f), true);
            caption.transform.rotation = rotation;
            for (int i = 0; i < DiceSets.Length; i++)
            {
                // 시작 주사위는 고를 수 있는 사물이다: 받침 위에 실제 주사위 네 개, 앞에 이름·눈 명판.
                var home = new Vector3((i - 1) * 3.3f, 0f, 1.05f);
                var tab = PrimitiveFactory.Empty(transform, "DiceSet-" + DiceSets[i]).transform;
                tab.position = home;
                var rim = PrimitiveFactory.Cube(tab, "Selected", new Vector3(3.0f, 0.05f, 1.14f),
                    MaterialLibrary.Unlit(ArtPalette.Candle), new Vector3(0f, 0.025f, 0f));
                rim.SetActive(i == selectedDice);
                diceMarks.Add(rim);
                PrimitiveFactory.Cube(tab, "Tray", new Vector3(2.86f, 0.1f, 1.0f), MaterialLibrary.Lit(ArtPalette.Rail, 0.25f),
                    new Vector3(0f, 0.05f, 0f));
                PrimitiveFactory.Cube(tab, "TrayFelt", new Vector3(2.7f, 0.02f, 0.84f), MaterialLibrary.Lit(ArtPalette.Teal, 0.05f),
                    new Vector3(0f, 0.105f, 0f));
                var faces = data.StartingDice(DiceSets[i])[0].Faces;
                for (int d = 0; d < 4; d++)
                {
                    var die = DieView.Create(tab, catalog, $"Die{d}", home + new Vector3((d - 1.5f) * 0.66f, 0.115f, 0f));
                    die.transform.localScale = Vector3.one * 0.78f;
                    die.transform.localPosition += Vector3.down * (DieView.Size * 0.11f);
                    die.ShowReady(faces, d + 1);
                    die.transform.localRotation = Quaternion.Euler(0f, (d * 37) % 17 - 8f, 0f);
                }

                var plate = PanelModels.Create(tab, "Board", new Vector2(2.7f, 0.62f), new Vector3(0f, 0.3f, -1.02f), ArtPalette.Soot, 0.08f);
                plate.transform.localRotation = rotation;
                var hit = PrimitiveFactory.Empty(tab, "Hit", new Vector3(0f, 0.4f, -0.2f)).AddComponent<BoxCollider>();
                hit.size = new Vector3(3.0f, 0.85f, 1.5f);
                tabHits[hit] = tabs.Count;
                var name = PrimitiveFactory.Text(tab, "Label", DiceLabels[i], 2.1f, ArtPalette.Mustard,
                    plate.transform.localPosition + rotation * new Vector3(0f, 0.12f, -0.04f), true);
                name.transform.localRotation = rotation;
                var line = PrimitiveFactory.Text(tab, "Faces", string.Join("  ", faces), 1.8f, ArtPalette.Bone,
                    plate.transform.localPosition + rotation * new Vector3(0f, -0.13f, -0.04f), true);
                line.transform.localRotation = rotation;
                tabs.Add(tab);
                tabHomes.Add(home);
                tabMotions.Add(null);
            }
        }

        private static string Label(TitleMenu item) => item switch
        {
            TitleMenu.NewGame => UiText.Get("title.menu.newGame", "새 게임"),
            TitleMenu.BattleOnly => UiText.Get("title.menu.battle", "전투만"),
            TitleMenu.ShopOnly => UiText.Get("title.menu.shop", "상점만"),
            TitleMenu.EventBattle => UiText.Get("title.menu.eventBattle", "이벤트 전투"),
            _ => UiText.Get("title.menu.quit", "게임 종료")
        };

        // ───────────────────────── 입력·연출 ─────────────────────────

        private void MoveTab(int index, float lift, float duration)
        {
            if (tabMotions[index] != null) StopCoroutine(tabMotions[index]);
            tabMotions[index] = StartCoroutine(Tween.Move(tabs[index], tabHomes[index] + new Vector3(0f, lift, 0f), duration, Ease.OutCubic));
        }

        /// <summary>누름(0.08초 내려갔다 복귀) → 카메라 전진 0.6초, 마지막 0.5초 동안 Void 페이드아웃 → 콜백.</summary>
        private IEnumerator Choose(int index)
        {
            busy = true;
            var item = Menu[index];
            MoveTab(index, -0.05f, 0.08f);
            yield return new WaitForSeconds(0.08f);
            MoveTab(index, LiftHeight, 0.08f);
            yield return new WaitForSeconds(0.08f);

            var pushTarget = Vector3.Lerp(Target, tabHomes[index], 0.35f);
            StartCoroutine(CameraPose.BlendTo(cam, CameraPose.Orbit(pushTarget, PushDistance, CameraPose.SelectPitch), 0.6f));
            yield return new WaitForSeconds(0.1f);
            yield return Tween.Run(FadeSeconds, Ease.Linear, SetFade);

            if (onSelect == null) Debug.LogWarning($"TitleScreen: '{item}' 선택, 하지만 Initialize로 받은 콜백이 없다(씬 흐름 연결 필요).");
            onSelect?.Invoke(item);
        }

        // ───────────────────────── 테이블·조명·페이드 ─────────────────────────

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

        /// <summary>페이드용 Void 덮개(화면 어둠 덮개는 §5 3D 규칙의 예외). 카메라 바로 앞에 붙는다.</summary>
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
