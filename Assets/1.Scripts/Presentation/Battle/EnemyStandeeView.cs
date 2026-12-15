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
        private float height;
        private GameObject flash;
        private GameObject shade;
        private bool busy;
        private bool dead;
        private ArtSlotCatalog catalog;
        private GameObject outline;
        private Transform header;
        private float headerTagWidth;
        private GameObject phaseMark;

        public EnemyDefinition Definition { get; private set; }
        public float Height => height;

        public static EnemyStandeeView Create(Transform parent, ArtSlotCatalog catalog, EnemyDefinition enemy,
            Vector3 feetWorldPosition, float cameraPitchDegrees)
        {
            var go = new GameObject($"Enemy[{enemy.Id}]");
            go.transform.SetParent(parent, false);
            go.transform.position = feetWorldPosition;
            var view = go.AddComponent<EnemyStandeeView>();
            view.Build(catalog, enemy, cameraPitchDegrees);
            return view;
        }

        public static float HeightFor(EnemyTier tier)
        {
            switch (tier)
            {
                case EnemyTier.Elite: return 2.8f;
                case EnemyTier.Boss: return 3.2f;
                default: return 2.4f;
            }
        }

        private void Build(ArtSlotCatalog catalog, EnemyDefinition enemy, float pitch)
        {
            Definition = enemy;
            this.catalog = catalog;
            height = HeightFor(enemy.Tier);
            var width = height * (enemy.Tier == EnemyTier.Boss ? 0.8f : 0.75f);
            leanDegrees = pitch * 0.5f; // standeeLean 0.5

            // 바닥: 그림자 타원과 받침(회전하지 않는다)
            var shadow = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyShadow, catalog, new Vector3(0.1f, 0.01f, 0.08f));
            shadow.transform.localScale = new Vector3(width * 1.05f, 1f, width * 0.45f);
            var basePlate = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyBase, catalog, new Vector3(0f, 0.04f, 0f));
            basePlate.transform.localScale = new Vector3(width * 0.8f, 0.08f, width * 0.65f);

            // 판: 발밑 피벗에서 뒤로 기울임
            pivot = PrimitiveFactory.Empty(transform, "Pivot", new Vector3(0f, 0.08f, 0f)).transform;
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

            // 이름과 그림을 형제로 두고 보스도 상단 안전 영역 안에 둔다.
            header = PrimitiveFactory.Empty(transform, "Header", new Vector3(0f, Mathf.Min(height + 0.24f, 3.02f), 0f)).transform;
            header.rotation = Quaternion.Euler(pitch, 0f, 0f);
            var tag = ArtResolver.CreateSlot(header, ArtSlotKeys.EnemyNameTag, catalog);
            tag.transform.localScale = new Vector3(2.6f, 0.4f, 1f);
            headerTagWidth = tag.transform.localScale.x;
            var label = PrimitiveFactory.Text(header, "Name", EnemyText.Name(enemy), 2.2f, ArtPalette.Ink,
                Vector3.back * 0.01f, true);
            var widthNeeded = label.GetPreferredValues(label.text).x;
            if (widthNeeded > 2.4f) label.fontSize *= 2.4f / widthNeeded;
            // 조명 앞에 떠 있는 이름표가 뒤 레일에 직사각형 그림자를 남기지 않게 한다.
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
            var forward = Quaternion.Euler(leanDegrees - 28f, 0f, 0f);
            var start = pivot.localPosition;
            yield return Tween.Run(0.12f, Ease.OutCubic, t =>
            {
                pivot.localRotation = Quaternion.Slerp(from, forward, t);
                pivot.localPosition = start + new Vector3(0f, 0f, -0.35f * t);
            });
            yield return Tween.Run(0.22f, Ease.InOutCubic, t =>
            {
                pivot.localRotation = Quaternion.Slerp(forward, from, t);
                pivot.localPosition = start + new Vector3(0f, 0f, -0.35f * (1f - t));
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
            var forward = Quaternion.Euler(leanDegrees - 36f, 0f, 0f);
            var start = pivot.localPosition;
            var lunge = new Vector3(0f, 0f, -0.5f);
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
            shade.SetActive(true);
            var from = pivot.localRotation;
            var down = Quaternion.Euler(leanDegrees + 80f, 0f, 0f);
            yield return Tween.Run(0.6f, Ease.OutBack, t => pivot.localRotation = Quaternion.SlerpUnclamped(from, down, t));
            dead = true; // 처치 뒤에는 호흡을 다시 켜지 않는다
        }
    }
}
