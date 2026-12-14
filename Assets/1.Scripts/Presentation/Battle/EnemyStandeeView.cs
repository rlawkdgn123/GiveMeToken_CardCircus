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
            height = HeightFor(enemy.Tier);
            var width = height * (enemy.Tier == EnemyTier.Boss ? 0.8f : 0.75f);
            leanDegrees = pitch * 0.5f; // standeeLean 0.5

            // 바닥: 그림자 타원과 받침(회전하지 않는다)
            var shadow = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyShadow, catalog, new Vector3(0.1f, 0.01f, 0.08f));
            shadow.transform.localScale = new Vector3(width * 1.05f, 1f, width * 0.45f);
            var basePlate = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyBase, catalog, new Vector3(0f, 0.04f, 0f));
            basePlate.transform.localScale = new Vector3(width * 0.8f, 1f, width * 0.8f);

            // 판: 발밑 피벗에서 뒤로 기울임
            pivot = PrimitiveFactory.Empty(transform, "Pivot", new Vector3(0f, 0.08f, 0f)).transform;
            pivot.localRotation = Quaternion.Euler(leanDegrees, 0f, 0f);

            var outlineColor = OutlineFor(enemy.Tier);
            PrimitiveFactory.Quad(pivot, "Outline", new Vector2(width * 1.05f, height * 1.03f),
                MaterialLibrary.Unlit(outlineColor), new Vector3(0f, height * 0.5f, 0.004f));

            var standee = ArtResolver.CreateSlot(pivot, ArtSlotKeys.EnemyStandee, catalog);
            standee.transform.localScale = new Vector3(height, height, 1f);

            AddTierDecor(enemy.Tier, width);

            // 피격 플래시·처치 어둠 덮개(슬롯 내용과 무관하게 동작)
            flash = PrimitiveFactory.Quad(pivot, "Flash", new Vector2(width * 1.05f, height * 1.03f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Bone, 0.75f), null, true), new Vector3(0f, height * 0.5f, -0.02f));
            flash.SetActive(false);
            shade = PrimitiveFactory.Quad(pivot, "Shade", new Vector2(width * 1.05f, height * 1.03f),
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.65f), null, true), new Vector3(0f, height * 0.5f, -0.022f));
            shade.SetActive(false);

            // 이름표: 판 위쪽에 따로 둔다(기울이지 않음)
            var tag = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyNameTag, catalog, new Vector3(0f, height + 0.75f, 0.1f));
            tag.transform.localScale = new Vector3(2.2f, 0.5f, 1f);
            tag.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            var name = UiText.Get("enemy." + enemy.Id + ".name", enemy.Id);
            var label = PrimitiveFactory.Text(tag.transform, "Name", name, 0.22f * 10f, ArtPalette.Ink, new Vector3(0f, 0f, -0.01f), true);
            label.transform.localScale = new Vector3(1f / 2.2f, 1f / 0.5f, 1f); // 슬롯 scale 보정
            label.textWrappingMode = TextWrappingModes.NoWrap;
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

        /// <summary>엘리트: 뿔 한 쌍. 보스: 왕관(세운 막대 세 개). 임시 장식이라 슬롯 밖에 얹는다.</summary>
        private void AddTierDecor(EnemyTier tier, float width)
        {
            if (tier != EnemyTier.Elite && tier != EnemyTier.Boss) return;

            var color = tier == EnemyTier.Boss ? ArtPalette.Mustard : ArtPalette.Stripe;
            var material = MaterialLibrary.Lit(color, 0.35f);
            var headY = height * 0.78f + height * 0.17f;
            if (tier == EnemyTier.Elite)
            {
                foreach (var side in new[] { -1f, 1f })
                {
                    var horn = PrimitiveFactory.Cube(pivot, side < 0 ? "HornL" : "HornR", new Vector3(0.1f, height * 0.16f, 0.03f), material,
                        new Vector3(side * height * 0.14f, headY, -0.015f));
                    horn.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 28f);
                }
            }
            else
            {
                for (var i = -1; i <= 1; i++)
                {
                    var spike = PrimitiveFactory.Cube(pivot, $"Crown{i + 2}", new Vector3(0.09f, height * (i == 0 ? 0.16f : 0.12f), 0.03f),
                        material, new Vector3(i * height * 0.1f, headY, -0.015f));
                    spike.transform.localRotation = Quaternion.Euler(0f, 0f, i * -10f);
                }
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
