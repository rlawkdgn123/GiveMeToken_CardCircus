using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using BigInteger = System.Numerics.BigInteger;
using Game.Data.Simulation;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 전투 화면 진입점(A-8): 빈 씬 루트에 이 컴포넌트 하나만 두면 테이블·조명·배경·카메라를 코드로 만든다.
    /// 규칙은 계산하지 않는다. 이 단계(P1)는 빈 테이블 정적 배치까지이고, 카드·주사위·적·연결은 P2~P5에서 추가한다.
    /// </summary>
    public sealed partial class BattleScreen : MonoBehaviour
    {
        [SerializeField] private ArtSlotCatalog catalog;
        [SerializeField] private Camera targetCamera;
        [Tooltip("P5(전투 연결) 전까지 손패 배치를 확인하기 위한 샘플 카드를 보인다.")]
        [SerializeField] private bool showSampleHand = true;

        private Transform tableRoot;
        private Transform vignette;
        private Light spotLight;
        private Camera cam;
        private HandView hand;
        private PileView drawPile;
        private PileView discardPile;
        private DiceRowView playerDice;
        private DiceRowView opponentDice;
        private EnemyStandeeView enemyStandee;
        private EnemyInfoBoardView enemyInfo;
        private ForecastRowView forecastRow; // 적 덱 행의 예고 카드 칸·적 덱·버린 더미(적 덱 없는 적은 null)
        private Coroutine sampleRoll;

        public Transform TableRoot => tableRoot;
        public ArtSlotCatalog Catalog => catalog;
        public HandView Hand => hand;
        public PileView DrawPile => drawPile;
        public PileView DiscardPile => discardPile;
        public DiceRowView PlayerDice => playerDice;
        public DiceRowView OpponentDice => opponentDice;
        public EnemyStandeeView EnemyStandee => enemyStandee;
        public EnemyInfoBoardView EnemyInfo => enemyInfo;

        /// <summary>예고 카드 칸(N45, 호버 정보 UI가 칸 카드와 위치를 읽는다). 적 덱 없는 적은 null.</summary>
        public ForecastRowView ForecastRow => forecastRow;

        private void Awake()
        {
            MaterialLibrary.Configure(catalog);
            BattleTableArt.RegisterAll();
            BattleCardArt.RegisterAll();
            BattleDiceArt.RegisterAll();
            BattleEnemyArt.RegisterAll();
            cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camObject.AddComponent<Camera>();
            }

            BuildTable();
            BuildLights();
            BuildBackdrop();
            SetupCamera();
            BuildHandAndPiles();
            BuildDice();
            BuildEnemy();
            BuildRunObjects();
        }

        private void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;

        private void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;

        /// <summary>렌더 직전마다 비네트를 그 카메라의 실제 출력 비율에 맞춘다(배치 캡처·해상도 변경 때 4:3로 남는 문제 방지).</summary>
        private void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera rendering)
        {
            if (rendering == cam) FitVignette();
        }

        private void LateUpdate()
        {
            if (Game.Presentation.SettingsOverlay.Blocked) return;
            FitVignette();
            UpdateSampleInput();
            UpdateSampleEnemyInput();
            UpdateRunHover();
            UpdateLeverageInput();
            UpdateDrag();
            UpdateHoverInfo();
        }

        private void SetupCamera()
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ArtPalette.Void;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80f;
            BattleLayout.Pose.ApplyTo(cam);

            var slot = ArtResolver.CreateSlot(cam.transform, ArtSlotKeys.FrameVignette, catalog);
            slot.name = "Slot[Frame.Vignette]";
            vignette = slot.transform;
            FitVignette();
        }

        /// <summary>
        /// 보스 단계 전환 분위기(§6.10 ②): 비네트가 0.3초 동안 한 번 깊어졌다 돌아오고, 스포트라이트는 같은 시간에 Blood 쪽으로 물든다.
        /// 판단: 전환은 한 번뿐이고 전환 뒤 표식도 전투 끝까지 유지하므로 물든 조명도 전투가 끝날 때까지 되돌리지 않는다.
        /// </summary>
        public IEnumerator PlayPhaseMood()
        {
            const float duration = 0.3f;
            const float bloodShare = 0.35f;

            GameObject overlay = null;
            Renderer overlayRenderer = null;
            var block = new MaterialPropertyBlock();
            if (vignette != null)
            {
                var texture = ProceduralTextures.Vignette(ArtPalette.WithAlpha(ArtPalette.Void, 0.85f), 128, 0.35f);
                overlay = PrimitiveFactory.Quad(vignette, "PhaseVignette", Vector2.one,
                    MaterialLibrary.Unlit(ArtPalette.TextureTint, texture, true), new Vector3(0f, 0f, -0.001f));
                overlayRenderer = overlay.GetComponent<Renderer>();
                SetOverlayAlpha(overlayRenderer, block, 0f);
            }

            Color fromLight = spotLight != null ? spotLight.color : (Color)ArtPalette.TextureTint;
            var toLight = Color.Lerp(fromLight, ArtPalette.Blood, bloodShare);
            yield return Tween.Run(duration, Ease.Linear, t =>
            {
                if (overlayRenderer != null) SetOverlayAlpha(overlayRenderer, block, Mathf.Sin(t * Mathf.PI));
                if (spotLight != null) spotLight.color = Color.Lerp(fromLight, toLight, Ease.OutCubic(t));
            });

            if (spotLight != null) spotLight.color = toLight;
            if (overlay != null) Destroy(overlay);
        }

        // 공유 재질을 바꾸지 않고 이 쿼드만 투명도를 조절한다.
        private static void SetOverlayAlpha(Renderer renderer, MaterialPropertyBlock block, float alpha)
        {
            Color tint = ArtPalette.TextureTint;
            tint.a = alpha;
            block.SetColor("_BaseColor", tint);
            block.SetColor("_Color", tint);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>비네트 쿼드가 카메라 시야를 정확히 덮도록 크기를 맞춘다(비율이 바뀌어도 유지).</summary>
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

        private void BuildTable()
        {
            // 테이블 당기기(§6.14.1): 천·레일·모서리 장식을 한꺼번에 카메라 쪽으로. 구역선과 사물 앵커는 BattleLayout 좌표가 이미 옮겨져 있다.
            tableRoot = PrimitiveFactory.Empty(transform, "Table", new Vector3(0f, 0f, BattleLayout.TableShiftZ)).transform;

            var cloth = ArtResolver.CreateSlot(tableRoot, ArtSlotKeys.TableCloth, catalog);
            cloth.transform.localScale = new Vector3(BattleLayout.TableWidth, 1f, BattleLayout.TableDepth);

            var w = BattleLayout.TableWidth;
            var d = BattleLayout.TableDepth;
            var t = BattleLayout.RailThickness;
            var h = BattleLayout.RailHeight;
            // 레일은 천 가장자리 바깥에 둔다. 윗면이 천보다 살짝 위(h/2)에 오게 한다.
            AddRail("Rail.Far", new Vector3(0f, h * 0.5f - 0.02f, d * 0.5f + t * 0.5f), new Vector3(w + t * 2f, h, t));
            // 앞 레일은 낮게: 세워 둔 손패 카드 아래 끝을 가리지 않게 한다(Battle-P1-P4 캡처에서 확인).
            const float nearH = 0.12f;
            AddRail("Rail.Near", new Vector3(0f, nearH * 0.5f - 0.02f, -d * 0.5f - t * 0.5f), new Vector3(w + t * 2f, nearH, t));
            AddRail("Rail.Left", new Vector3(-w * 0.5f - t * 0.5f, h * 0.5f - 0.02f, 0f), new Vector3(t, h, d));
            AddRail("Rail.Right", new Vector3(w * 0.5f + t * 0.5f, h * 0.5f - 0.02f, 0f), new Vector3(t, h, d));

            var cornerX = w * 0.5f + t * 0.5f;
            var cornerZ = d * 0.5f + t * 0.5f;
            AddCorner("Corner.FL", new Vector3(-cornerX, h + 0.12f, cornerZ));
            AddCorner("Corner.FR", new Vector3(cornerX, h + 0.12f, cornerZ));
            AddCorner("Corner.NL", new Vector3(-cornerX, h + 0.12f, -cornerZ));
            AddCorner("Corner.NR", new Vector3(cornerX, h + 0.12f, -cornerZ));

            BuildZoneOutlines();
        }

        private void AddRail(string name, Vector3 position, Vector3 size)
        {
            var slot = ArtResolver.CreateSlot(tableRoot, ArtSlotKeys.TableRail, catalog, position);
            slot.name = $"Slot[{name}]";
            slot.transform.localScale = size;
        }

        private void AddCorner(string name, Vector3 position)
        {
            var slot = ArtResolver.CreateSlot(tableRoot, ArtSlotKeys.TableCorner, catalog, position);
            slot.name = $"Slot[{name}]";
            slot.transform.localScale = Vector3.one * 0.3f;
        }

        /// <summary>구역 경계선: Mustard 가는 선(알파 약 35 %). 천 위 0.01 높이에 얇은 쿼드 4개로 만든다.</summary>
        private void BuildZoneOutlines()
        {
            var outlines = PrimitiveFactory.Empty(transform, "ZoneOutlines"); // 구역 좌표가 이미 옮겨져 있어 Table 아래에 두지 않는다
            var material = MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Mustard, 0.35f), transparent: true);
            const float line = 0.04f;
            foreach (var zone in BattleLayout.OutlinedZones)
            {
                var cx = zone.Center.x;
                var cz = zone.Center.y;
                var hw = zone.Size.x * 0.5f;
                var hd = zone.Size.y * 0.5f;
                PrimitiveFactory.Quad(outlines.transform, zone.Name + ".N", new Vector2(zone.Size.x, line), material,
                    new Vector3(cx, 0.01f, cz + hd), facingUp: true);
                PrimitiveFactory.Quad(outlines.transform, zone.Name + ".S", new Vector2(zone.Size.x, line), material,
                    new Vector3(cx, 0.01f, cz - hd), facingUp: true);
                PrimitiveFactory.Quad(outlines.transform, zone.Name + ".W", new Vector2(line, zone.Size.y), material,
                    new Vector3(cx - hw, 0.01f, cz), facingUp: true);
                PrimitiveFactory.Quad(outlines.transform, zone.Name + ".E", new Vector2(line, zone.Size.y), material,
                    new Vector3(cx + hw, 0.01f, cz), facingUp: true);
            }
        }

        /// <summary>
        /// 주광 = 테이블 위로 떨어지는 따뜻한 스포트라이트 한 줄기, 보조 = 모서리 점광 2개(ART_BIBLE §4).
        /// 강도는 URP 기준 처음 값이며 캡처를 보고 조정한다.
        /// </summary>
        private void BuildLights()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.12f, 0.11f);
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0f; // 기본 하늘 반사로 푸르게 번지는 것을 막는다

            var lights = PrimitiveFactory.Empty(transform, "Lights");

            var spot = new GameObject("Spotlight");
            spot.transform.SetParent(lights.transform, false);
            spot.transform.position = new Vector3(0f, 11f, -3.5f + BattleLayout.TableShiftZ);
            spot.transform.LookAt(new Vector3(0f, 0f, 0.4f + BattleLayout.TableShiftZ));
            spotLight = spot.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.color = new Color32(0xFF, 0xD9, 0xA8, 0xFF);
            spotLight.intensity = 150f;
            spotLight.range = 30f;
            spotLight.spotAngle = 75f;
            spotLight.innerSpotAngle = 40f;
            spotLight.shadows = LightShadows.Soft;

            AddPointLight(lights.transform, "Bulb.FL", new Vector3(-8.3f, 1.2f, 4.7f + BattleLayout.TableShiftZ), 8f);
            AddPointLight(lights.transform, "Bulb.FR", new Vector3(8.3f, 1.2f, 4.7f + BattleLayout.TableShiftZ), 8f);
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

        /// <summary>천막 뒷벽과 바닥. 테이블 밖은 빛이 거의 닿지 않는 어둠이다.</summary>
        private void BuildBackdrop()
        {
            var backdrop = PrimitiveFactory.Empty(transform, "Backdrop");

            var tent = ArtResolver.CreateSlot(backdrop.transform, ArtSlotKeys.BackdropTent, catalog,
                new Vector3(0f, 7f, 10f));
            tent.transform.localScale = new Vector3(44f, 22f, 1f);

            // 바닥: 아주 어두운 평면(테이블 아래). 천막 안쪽 바닥 느낌.
            PrimitiveFactory.Quad(backdrop.transform, "Floor", new Vector2(60f, 40f),
                MaterialLibrary.Lit(ArtPalette.Void, 0.05f), new Vector3(0f, -0.6f, 0f), facingUp: true);

            AddFlag(backdrop.transform, new Vector3(-11f, 6f, 9.5f));
            AddFlag(backdrop.transform, new Vector3(11f, 6f, 9.5f));
        }

        /// <summary>적 스탠디와 정보 간판(P4). 실제 적은 전투 연결(P5)에서 BattleState.Enemy로 만든다.</summary>
        public void ShowEnemy(EnemyDefinition enemy)
        {
            if (enemyStandee != null) Destroy(enemyStandee.gameObject);
            if (enemyInfo != null) Destroy(enemyInfo.gameObject);
            if (forecastRow != null) Destroy(forecastRow.gameObject);
            forecastRow = null;

            // 적 판넬(§6.14.2): 독립 앵커, 밑변은 건너편 레일 뒤(Y −0.4), Y축으로만 카메라를 향한다.
            var panelBase = new Vector3(BattleLayout.EnemyPanelSpot.x, BattleLayout.EnemyPanelBaseY, BattleLayout.EnemyPanelSpot.y);
            // 적 덱 행(N40)은 상대 주사위 4자리를 모두 쓴다.
            opponentDice.SetOpponentCount(enemy.Deck != null ? EnemyDeckDefinition.DiceCount : enemy.AttackDiceCount);
            enemyStandee = EnemyStandeeView.Create(transform, catalog, enemy, panelBase, cam.transform.position);
            var infoSpot = BattleLayout.OnTable(BattleLayout.EnemyInfoBoardSpot, 1.6f);
            enemyInfo = EnemyInfoBoardView.Create(transform, catalog, enemy, infoSpot, CameraPose.BattlePitch,
                BattleLayout.EnemyInfoBoardYawDegrees);
            // 예고 칸(§6.14.3): 적 덱 행만. 공격 주사위 적은 칸 테두리까지 그리지 않는다.
            if (enemy.Deck != null)
                forecastRow = ForecastRowView.Create(transform, catalog, cam, CameraPose.BattlePitch);
        }

        private void BuildEnemy()
        {
            if (!showSampleHand) return;
            var sample = SampleEnemy();
            ShowEnemy(sample);
        }

        /// <summary>확인용 샘플 적(규칙 데이터 아님). 엘리트 등급으로 크기·장식을 확인한다. H=피격, A=공격, K=처치 키로 반응을 본다.</summary>
        private static EnemyDefinition SampleEnemy() =>
            new EnemyDefinition("sample.elite", 1, EnemyTier.Elite, 36, 2, 2, new[] { 2, 3, 3, 4, 4, 5 });

        private void UpdateSampleEnemyInput()
        {
            if (!showSampleHand || enemyStandee == null) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.hKey.wasPressedThisFrame) StartCoroutine(enemyStandee.PlayHit());
            if (keyboard.aKey.wasPressedThisFrame) StartCoroutine(enemyStandee.PlayAttack());
            if (keyboard.kKey.wasPressedThisFrame) StartCoroutine(enemyStandee.PlayKnockOut());
        }

        /// <summary>내 주사위 4개 줄과 상대 주사위 줄(P3). 번호 1~4는 고정 순서다.</summary>
        private void BuildDice()
        {
            var playerCenter = BattleLayout.OnTable(BattleLayout.PlayerDiceZone.Center);
            playerDice = DiceRowView.Create(transform, catalog, "PlayerDice", playerCenter, CardEvaluator.DiceCount, BattleLayout.DiceSpacing, true);
            var opponentCenter = BattleLayout.OnTable(BattleLayout.OpponentDiceZone.Center);
            opponentDice = DiceRowView.Create(transform, catalog, "OpponentDice", opponentCenter, 4, BattleLayout.DiceSpacing, false);

            if (showSampleHand) ShowSampleDice();
        }

        /// <summary>
        /// 확인용 샘플 주사위(규칙 데이터 아님): 0, 보통, 3자리, 4자리 값으로 표시 규칙을 확인한다. 스페이스 키로 굴림 연출을 확인한다.
        /// </summary>
        private readonly int[][] SampleFaces =
        {
            new[] { 0, 1, 2, 3, 4, 5 },
            new[] { 1, 2, 3, 4, 5, 12 },
            new[] { 0, 0, 5, 6, 7, 100 },
            new[] { 2, 3, 4, 5, 6, 1234 },
        };

        private void ShowSampleDice()
        {
            for (var i = 0; i < SampleFaces.Length; i++)
            {
                var faces = SampleFaceList(i);
                playerDice.SetFaces(i, faces);
                playerDice.ShowValue(i, i == 0 ? faces[0] : faces[5]);
            }

            var enemyFaces = new List<BigInteger>();
            foreach (var face in new[] { 2, 3, 3, 4, 4, 5 }) enemyFaces.Add(face);
            for (var i = 0; i < opponentDice.Count; i++) opponentDice.SetFaces(i, enemyFaces);
            opponentDice.ShowReady();
        }

        private List<BigInteger> SampleFaceList(int die)
        {
            var list = new List<BigInteger>();
            foreach (var face in SampleFaces[die]) list.Add(face);
            return list;
        }

        private void UpdateSampleInput()
        {
            if (!showSampleHand || sampleRoll != null) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame) return;
            sampleRoll = StartCoroutine(PlaySampleRoll());
        }

        private System.Collections.IEnumerator PlaySampleRoll()
        {
            var rolled = new List<BigInteger>();
            for (var i = 0; i < SampleFaces.Length; i++)
            {
                var faces = SampleFaces[i];
                rolled.Add(faces[Random.Range(0, faces.Length)]);
            }

            yield return playerDice.PlayCardRolls(rolled, rolled, null);
            sampleRoll = null;
        }

        /// <summary>손패 줄과 드로우·버림 더미를 만든다(P2). 손패는 화면과 평행하게 세워 두고 더미는 테이블에 눕힌다.</summary>
        private void BuildHandAndPiles()
        {
            var handPosition = BattleLayout.OnTable(BattleLayout.HandZone.Center, BattleLayout.HandHeight);
            hand = HandView.Create(transform, cam, catalog, new DefaultCardTextSource(), handPosition, CameraPose.BattlePitch);
            hand.transform.localScale = Vector3.one * BattleLayout.HandScale;

            drawPile = PileView.Create(transform, ArtSlotKeys.TableDeckDraw, catalog,
                BattleLayout.OnTable(BattleLayout.DrawPileSpot), CameraPose.BattlePitch, cam);
            discardPile = PileView.Create(transform, ArtSlotKeys.TableDeckDiscard, catalog,
                BattleLayout.OnTable(BattleLayout.DiscardPileSpot), CameraPose.BattlePitch, cam);

            if (showSampleHand) ShowSampleHand();
        }

        /// <summary>
        /// 카드 배치 확인용 손패와 더미 장수. 손패는 실제 카드 데이터에서 고른다.
        /// </summary>
        private void ShowSampleHand()
        {
            var entries = SimulationDataLoader.LoadDefault().Settings.Shop.Cards.Products
                .Take(4).Select(product => new HandEntry(product.Card)).ToArray();
            hand.SetCards(entries);
            hand.SetFatalWarning(2, true);
            drawPile.SetCount(8);
            discardPile.SetCount(3);
        }

        private void AddFlag(Transform parent, Vector3 position)
        {
            var slot = ArtResolver.CreateSlot(parent, ArtSlotKeys.BackdropFlag, catalog, position);
            slot.transform.localScale = new Vector3(1.6f, 6f, 1f);
        }
    }
}
