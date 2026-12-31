using System.Collections;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 스탠디(ART_BIBLE §6.4): 받침 위에 선 판. 발밑 피벗에서 카메라 쪽으로 기울이고(카메라 pitch의 절반),
    /// 등급(일반·엘리트·보스)별로 크기와 외곽선·장식이 다르다. 반응(호흡·공격·피격·처치)은 피벗 트랜스폼과 덮개 틴트에만 걸어서
    /// 슬롯 내용이 임시든 실제 그림이든 동작한다. 규칙은 계산하지 않는다.
    /// </summary>
    public sealed class EnemyStandeeView : MonoBehaviour
    {
        private const float BreatheSpeed = 1.6f;
        private const float BreatheAmount = 0.012f;

        private Transform pivot;
        private float leanDegrees;
        private float height;        // 판 전체 높이(밑변 Y −0.4 포함). 보이는 높이는 visibleHeight
        private float visibleHeight; // 테이블 면 위로 보이는 높이(§6.14.2: 일반 1.9 · 엘리트 2.2 · 보스 2.55)
        private GameObject flash;
        private GameObject shade;
        private bool busy;
        private bool dead;
        private ArtSlotCatalog catalog;
        private GameObject outline;
        private Transform header;           // 판 아래 건너편 레일 앞면의 이름 명판(N45: 판 위 이름표는 없앴다)
        private float headerTagWidth;
        private GameObject phaseMark;

        public EnemyDefinition Definition { get; private set; }

        /// <summary>테이블 면 위로 보이는 높이(§6.14.2).</summary>
        public float Height => visibleHeight;

        /// <summary>피해 숫자·막음 팝업의 기준점(월드): 보이는 높이의 60% 지점, 판 앞(카메라 쪽) 0.2.</summary>
        public Vector3 HitPoint => new Vector3(transform.position.x, visibleHeight * 0.6f, transform.position.z - 0.2f);

        /// <summary>
        /// 적 판넬(§6.14.2). baseWorldPosition = 판 밑변 가운데(테이블 건너편 레일 바깥, Y −0.4로 레일 뒤에 숨는다).
        /// 판은 Y축으로만 카메라 위치를 향해 돌고(옆으로 눕거나 화면에 붙은 평면이 되지 않는다) 뒤로 5° 기울어 있다.
        /// </summary>
        public static EnemyStandeeView Create(Transform parent, ArtSlotCatalog catalog, EnemyDefinition enemy,
            Vector3 baseWorldPosition, Vector3 cameraWorldPosition)
        {
            var go = new GameObject($"Enemy[{enemy.Id}]");
            go.transform.SetParent(parent, false);
            go.transform.position = baseWorldPosition;
            // 판 앞면(-Z)이 카메라 쪽을 보도록 Y축 회전만 준다.
            var toCamera = cameraWorldPosition - baseWorldPosition;
            go.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(-toCamera.x, -toCamera.z) * Mathf.Rad2Deg, 0f);
            var view = go.AddComponent<EnemyStandeeView>();
            view.Build(catalog, enemy);
            return view;
        }

        /// <summary>테이블 면 위로 보이는 높이(시안 A 시작 값, 머리끝이 화면 위 세이프 영역 안: 카메라 그대로일 때 Z 4.1에서 한계 약 2.65).</summary>
        public static float HeightFor(EnemyTier tier)
        {
            switch (tier)
            {
                case EnemyTier.Elite: return 2.2f;
                case EnemyTier.Boss: return 2.55f;
                default: return 1.9f;
            }
        }

        private void Build(ArtSlotCatalog catalog, EnemyDefinition enemy)
        {
            Definition = enemy;
            this.catalog = catalog;
            visibleHeight = HeightFor(enemy.Tier);
            // 판 전체 높이 = 보이는 높이 + 레일 뒤로 숨는 밑변(−EnemyPanelBaseY). 가로세로 3:4, 보스 4:5(판 전체 기준).
            height = visibleHeight - BattleLayout.EnemyPanelBaseY;
            var width = height * (enemy.Tier == EnemyTier.Boss ? 0.8f : 0.75f);
            leanDegrees = BattleLayout.EnemyPanelLeanDegrees;

            // 테이블 위 받침과 그림자는 없앤다(§6.14.2). 판은 밑변 피벗에서 뒤로 기울인다.
            pivot = PrimitiveFactory.Empty(transform, "Pivot").transform;
            pivot.localRotation = Quaternion.Euler(leanDegrees, 0f, 0f);

            var outlineColor = OutlineFor(enemy.Tier);
            outline = PrimitiveFactory.Quad(pivot, "Outline", new Vector2(width * 1.05f, height * 1.03f),
                MaterialLibrary.Unlit(outlineColor), new Vector3(0f, height * 0.5f, 0.038f));

            var standee = ArtResolver.CreateSlot(pivot, ArtSlotKeys.EnemyStandee, catalog);
            standee.transform.localScale = new Vector3(width, height, 1f);

            if (standee.FillKind == ArtFillKind.Placeholder) AddTierDecor(enemy.Tier, width);

            // 피격 플래시·처치 어둠 덮개(슬롯 내용과 무관하게 동작)
            flash = PrimitiveFactory.Quad(pivot, "Flash", new Vector2(width * 1.05f, height * 1.03f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Bone, 0.75f), null, true), new Vector3(0f, height * 0.5f, -0.02f));
            flash.SetActive(false);
            shade = PrimitiveFactory.Quad(pivot, "Shade", new Vector2(width * 1.05f, height * 1.03f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.65f), null, true), new Vector3(0f, height * 0.5f, -0.022f));
            shade.SetActive(false);

            // 이름(§6.14.2): 판 위 이름표는 세이프 영역을 넘으므로 없애고, 판 발치(건너편 레일 윗면 위)에 작은 Bone 명판 한 줄을 띄운다.
            // v2: 레일 앞면에 붙였을 때 예고 카드 위 끝이 가려 겹쳤다. 명판은 월드 좌표로 고정하고 카메라와 평행하게 세워 읽히게 한다
            // (판의 기울기·방향과 무관). 크기도 줄였다(이름은 적 정보 간판 맨 위에도 있다). 「2단계」 표식(MarkPhase)도 이 명판 오른쪽에 붙는다.
            header = PrimitiveFactory.Empty(transform, "NamePlate").transform;
            header.position = new Vector3(transform.position.x, BattleLayout.EnemyNamePlateY, BattleLayout.EnemyNamePlateZ);
            header.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
            var label = PrimitiveFactory.Text(header, "Name", EnemyText.Name(enemy), 1.4f, ArtPalette.Ink,
                Vector3.back * 0.01f, true);
            var widthNeeded = label.GetPreferredValues(label.text).x;
            const float maxLabelWidth = 2.0f;
            if (widthNeeded > maxLabelWidth) label.fontSize *= maxLabelWidth / widthNeeded;
            headerTagWidth = Mathf.Clamp(widthNeeded, 0.8f, maxLabelWidth) + 0.3f;
            PanelModels.Create(header, "NamePlateBoard", new Vector2(headerTagWidth, 0.2f), Vector3.zero, ArtPalette.Bone, 0.03f);
            // 조명 앞의 명판이 레일에 직사각형 그림자를 남기지 않게 한다.
            foreach (var renderer in header.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Color32 OutlineFor(EnemyTier tier)
        {
            switch (tier)
            {
                case EnemyTier.Elite: return ArtPalette.Stripe;
                case EnemyTier.Boss: return ArtPalette.Blood;
                default: return ArtPalette.BoneDim;
            }
        }

        private void AddTierDecor(EnemyTier tier, float width)
        {
            if (tier != EnemyTier.Elite && tier != EnemyTier.Boss) return;
            var boss = tier == EnemyTier.Boss;
            for (var i = -1; i <= 1; i++)
            {
                if (!boss && i == 0) continue;
                var spike = ProceduralModels.Triangle(pivot, boss ? ArtPalette.Mustard : ArtPalette.Stripe);
                spike.transform.localScale = new Vector3(width * 0.14f, height * (i == 0 ? 0.15f : 0.12f), 1f);
                spike.transform.localPosition = new Vector3(i * width * (boss ? 0.12f : 0.18f), height * 0.93f, -0.015f);
                spike.transform.localRotation = Quaternion.Euler(0f, 0f, -i * (boss ? 12f : 28f));
            }
        }

        private void Update()
        {
            if (busy || dead || pivot == null) return;
            var breathe = 1f + BreatheAmount * Mathf.Sin(Time.unscaledTime * BreatheSpeed);
            pivot.localScale = new Vector3(1f, breathe, 1f);
        }

        /// <summary>대기 호흡을 잠깐 멈추고 연출 코루틴을 돌린다.</summary>
        private IEnumerator Busy(IEnumerator routine)
        {
            busy = true;
            pivot.localScale = Vector3.one;
            yield return routine;
            busy = false;
        }

        /// <summary>공격: 앞(카메라 쪽)으로 기울며 튀어나왔다 돌아온다.</summary>
        public IEnumerator PlayAttack() => Busy(AttackRoutine());

        private IEnumerator AttackRoutine()
        {
            var from = pivot.localRotation;
            // 공격 = 플레이어 쪽으로 8° 숙임(§6.14.2).
            var forward = Quaternion.Euler(leanDegrees - 8f, 0f, 0f);
            var start = pivot.localPosition;
            yield return Tween.Run(0.12f, Ease.OutCubic, t =>
            {
                pivot.localRotation = Quaternion.Slerp(from, forward, t);
                pivot.localPosition = start + new Vector3(0f, 0f, -0.15f * t);
            });
            yield return Tween.Run(0.22f, Ease.InOutCubic, t =>
            {
                pivot.localRotation = Quaternion.Slerp(forward, from, t);
                pivot.localPosition = start + new Vector3(0f, 0f, -0.15f * (1f - t));
            });
        }

        /// <summary>피격: 좌우로 흔들리고 흰 플래시가 번쩍인다.</summary>
        public IEnumerator PlayHit() => Busy(HitRoutine());

        private IEnumerator HitRoutine()
        {
            flash.SetActive(true);
            yield return Tween.Shake(pivot, 0.12f, 0.25f);
            flash.SetActive(false);
        }

        /// <summary>보스 단계 전환(§6.10 ③): 공격 반응의 확대형. 더 깊이 앞으로 기울어 커진 채 크게 흔들리고 돌아온다(0.6초).</summary>
        public IEnumerator PlayPhaseShift() => Busy(PhaseShiftRoutine());

        private IEnumerator PhaseShiftRoutine()
        {
            var from = pivot.localRotation;
            // 보스 단계 전환 = 6° 숙임 + 흔들림(§6.14.2, 판은 레일 뒤라 앞으로 많이 나오지 않는다).
            var forward = Quaternion.Euler(leanDegrees - 6f, 0f, 0f);
            var start = pivot.localPosition;
            var lunge = new Vector3(0f, 0f, -0.2f);
            const float grow = 0.08f;
            yield return Tween.Run(0.15f, Ease.OutCubic, t =>
            {
                pivot.localRotation = Quaternion.Slerp(from, forward, t);
                pivot.localPosition = start + lunge * t;
                pivot.localScale = Vector3.one * (1f + grow * t);
            });
            yield return Tween.Shake(pivot, 0.16f, 0.25f, 5);
            yield return Tween.Run(0.2f, Ease.InOutCubic, t =>
            {
                pivot.localRotation = Quaternion.Slerp(forward, from, t);
                pivot.localPosition = start + lunge * (1f - t);
                pivot.localScale = Vector3.one * (1f + grow * (1f - t));
            });
            pivot.localRotation = from;
            pivot.localPosition = start;
            pivot.localScale = Vector3.one;
        }

        /// <summary>
        /// 전환 뒤 표시(§6.10): 외곽선을 Blood로 하고 이름표 오른쪽에 작은 「2단계」 표식을 단다. 전환은 한 번뿐이라 전투 끝까지 둔다.
        /// 보스의 기본 외곽선도 Blood이므로 테를 넓혀 바뀐 것이 보이게 한다.
        /// </summary>
        public void MarkPhase()
        {
            if (phaseMark != null) return;
            outline.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Unlit(ArtPalette.Blood);
            outline.transform.localScale = Vector3.Scale(outline.transform.localScale, new Vector3(1.04f, 1.03f, 1f));

            const float markWidth = 0.8f;
            const float markHeight = 0.3f;
            const float gap = 0.08f;
            var x = headerTagWidth * 0.5f + gap + markWidth * 0.5f;
            var slot = ArtResolver.CreateSlot(header, ArtSlotKeys.EnemyPhaseMark, catalog, new Vector3(x, 0f, 0f));
            slot.transform.localScale = new Vector3(markWidth, markHeight, 1f);
            phaseMark = slot.gameObject;

            // 글자는 슬롯 밖 형제로 둔다(실제 그림으로 교체돼도 유지).
            var label = PrimitiveFactory.Text(header, "PhaseMarkText", UiText.Get("battle.boss.phaseMark", "2단계"), 1.6f,
                ArtPalette.Bone, new Vector3(x, 0f, -0.01f), true);
            var widthNeeded = label.GetPreferredValues(label.text).x;
            if (widthNeeded > markWidth * 0.85f) label.fontSize *= markWidth * 0.85f / widthNeeded;

            foreach (var renderer in slot.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            label.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>처치: 뒤로 눕고 어두워진다(사라지지는 않고 그대로 남는다).</summary>
        public IEnumerator PlayKnockOut() => Busy(KnockOutRoutine());

        private IEnumerator KnockOutRoutine()
        {
            // 처치 = 뒤로 넘어가며 레일 뒤로 0.3 가라앉고 어두워진다(§6.14.2).
            shade.SetActive(true);
            var from = pivot.localRotation;
            var down = Quaternion.Euler(leanDegrees + 55f, 0f, 0f);
            var start = pivot.localPosition;
            yield return Tween.Run(0.6f, Ease.OutBack, t =>
            {
                pivot.localRotation = Quaternion.SlerpUnclamped(from, down, t);
                pivot.localPosition = start + Vector3.down * (0.3f * Mathf.Clamp01(t));
            });
            dead = true; // 처치 뒤에는 호흡을 다시 켜지 않는다
        }
    }
}
