using System.Collections;
using System.Text;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 적 정보 간판(ART_BIBLE §6.4.1): 어두운 목재 간판에 이름 / 인력 숫자 / 행동까지 남은 카드 수 / 공격 정보.
    /// 숫자는 호출하는 쪽이 전투 상태(EnemyManpower, RemainingEnemyCount)와 적 정의에서 받아 넘긴다(보이는 숫자 = 실제 값).
    /// 보스 단계 전환 눈금·표식은 P9에서 이 간판에 얹는다.
    /// </summary>
    public sealed class EnemyInfoBoardView : MonoBehaviour
    {
        public const float Width = 3.2f;
        public const float Height = 2.1f;
        private const float TextWidth = Width * 0.93f;
        private const float CountPeakScale = 1.3f;

        private TextMeshPro nameText;
        private BigNumberText manpowerText;
        private TextMeshPro countText;
        private TextMeshPro attackText;

        public EnemyDefinition Definition { get; private set; }

        public static EnemyInfoBoardView Create(Transform parent, ArtSlotCatalog catalog, EnemyDefinition enemy,
            Vector3 worldPosition, float cameraPitchDegrees)
        {
            var go = new GameObject("EnemyInfoBoard");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.rotation = Quaternion.Euler(cameraPitchDegrees, 0f, 0f); // 화면과 평행
            var view = go.AddComponent<EnemyInfoBoardView>();
            view.Build(catalog, enemy);
            return view;
        }

        private void Build(ArtSlotCatalog catalog, EnemyDefinition enemy)
        {
            Definition = enemy;

            var board = ArtResolver.CreateSlot(transform, ArtSlotKeys.EnemyInfoBoard, catalog);
            board.transform.localScale = new Vector3(Width, Height, 1f);
            PanelModels.AddTableStand(board);

            var name = EnemyText.Name(enemy);
            nameText = PrimitiveFactory.Text(transform, "Name", name, 2.2f, ArtPalette.Bone,
                new Vector3(0f, Height * 0.36f, -0.02f), true);
            FitLine(nameText, 2.2f);

            var manpower = PrimitiveFactory.Text(transform, "Manpower", "0", 7f, ArtPalette.Candle,
                new Vector3(0f, Height * 0.07f, -0.02f), true);
            manpowerText = manpower.gameObject.AddComponent<BigNumberText>();

            countText = PrimitiveFactory.Text(transform, "Count", string.Empty, 1.7f, ArtPalette.Bone,
                new Vector3(0f, -Height * 0.22f, -0.02f), false);

            attackText = PrimitiveFactory.Text(transform, "Attack", string.Empty, 1.55f, ArtPalette.BoneDim,
                new Vector3(0f, -Height * 0.38f, -0.02f), false);

            SetAttack(enemy.AttackDiceCount);
            SetManpower(enemy.Manpower);
            SetRemainingCount(enemy.CardsPerAction);
        }

        /// <summary>적 인력(체력). 값은 실제 숫자 그대로.</summary>
        public void SetManpower(BigInteger value) =>
            manpowerText.Show(value, Height * 10f * 0.33f, ArtPalette.Candle, maxWidth: TextWidth);

        /// <summary>행동까지 남은 카드 수(카드를 낼 때마다 줄어든다).</summary>
        public void SetRemainingCount(int remaining)
        {
            countText.text = UiText.Format("battle.enemy.count", "행동까지 {0}장", BigNumberFormat.ToText(remaining));
            FitLine(countText, 1.7f, TextWidth / CountPeakScale);
        }

        /// <summary>카운트가 줄 때 숫자가 짧게 튄다(§6.4).</summary>
        public IEnumerator PunchCount()
        {
            yield return Tween.Run(0.2f, Ease.OutCubic, t =>
                countText.transform.localScale = Vector3.one * (1f + (CountPeakScale - 1f) * Mathf.Sin(t * Mathf.PI)));
            countText.transform.localScale = Vector3.one;
        }

        /// <summary>공격 줄: 주사위 개수와 면(규칙 값 그대로).</summary>
        public void SetAttack(int attackDiceCount)
        {
            var faces = new StringBuilder();
            for (var i = 0; i < Definition.AttackFaces.Count; i++)
            {
                if (i > 0) faces.Append('/');
                faces.Append(Definition.AttackFaces[i]);
            }

            attackText.text = UiText.Format("battle.enemy.attack", "공격 주사위 {0}개 · 눈 {1}",
                BigNumberFormat.ToText(attackDiceCount), faces.ToString());
            FitLine(attackText, 1.55f);
        }

        private static void FitLine(TextMeshPro label, float fontSize, float maxWidth = TextWidth)
        {
            label.fontSize = fontSize;
            var width = label.GetPreferredValues(label.text).x;
            if (width > maxWidth) label.fontSize *= maxWidth / width;
        }
    }
}
