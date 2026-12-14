using BigInteger = System.Numerics.BigInteger;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 전투 카드 한 장의 화면 표현(ART_BIBLE §6.2). 카드 앞면 -Z가 보이고, 부모(손패 루트)가 카메라를 향하게 기울어 있다.
    /// 이름·비용·효과 문구는 슬롯 안에 굽지 않고 별도 텍스트로 올린다. 위치·기울기·크기는 목표값으로 부드럽게 따라간다.
    /// 이 컴포넌트는 규칙을 계산하지 않고 받은 카드 정의와 상태만 보인다.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        public const float Width = 1.5f;
        public const float Height = 2.1f;
        public const float Thickness = 0.04f;

        private const float Follow = 14f;

        private Vector3 targetPosition;
        private float targetRoll;
        private float targetScale = 1f;
        private float targetYaw;
        private float currentYaw;
        private float currentRoll;

        private GameObject outline;
        private TextMeshPro costText;

        public CardDefinition Definition { get; private set; }
        /// <summary>실제 전투 카드(없으면 샘플·미리보기용).</summary>
        public BattleCard Card { get; private set; }
        public bool IsHovered { get; private set; }
        public bool IsSelected { get; private set; }

        public static CardView Create(Transform parent, CardDefinition definition, BattleCard card,
            ArtSlotCatalog catalog, ICardTextSource textSource, BigInteger baseCardFaceBonus = default)
        {
            var go = new GameObject($"Card[{definition.Id}]");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<CardView>();
            view.Build(definition, card, catalog, textSource ?? new DefaultCardTextSource(), baseCardFaceBonus);
            return view;
        }

        private void Build(CardDefinition definition, BattleCard card, ArtSlotCatalog catalog,
            ICardTextSource textSource, BigInteger baseCardFaceBonus)
        {
            Definition = definition;
            Card = card;

            var box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Width, Height, Thickness);
            box.center = new Vector3(0f, 0f, Thickness * 0.5f);

            // 두께: Rail 색 직육면체(앞면 뒤쪽 +Z로 두께만큼).
            PrimitiveFactory.Cube(transform, "Body", new Vector3(Width, Height, Thickness),
                MaterialLibrary.Lit(ArtPalette.Rail, 0.2f), new Vector3(0f, 0f, Thickness * 0.5f));

            // 선택·호버 윤곽: 앞면보다 약간 크게 Candle 사각을 뒤에 깐다.
            outline = PrimitiveFactory.Quad(transform, "Outline", new Vector2(Width * 1.08f, Height * 1.06f),
                MaterialLibrary.Unlit(ArtPalette.Candle), new Vector3(0f, 0f, -0.0005f));
            outline.SetActive(false);

            var face = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardFaceBattle, catalog, new Vector3(0f, 0f, -0.002f));
            face.transform.localScale = new Vector3(Width, Height, 1f);

            var art = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardArt, catalog, new Vector3(0f, Height * 0.15f, -0.006f));
            art.transform.localScale = new Vector3(Width * 0.88f, Height * 0.38f, 1f);

            var costPos = new Vector3(-Width * 0.5f + Width * 0.15f, Height * 0.5f - Height * 0.08f, -0.01f);
            var cost = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardCost, catalog, costPos);
            cost.transform.localScale = Vector3.one * (Width * 0.22f);

            costText = PrimitiveFactory.Text(transform, "CostText", BigNumberFormat.ToText(definition.Cost), 2.2f, ArtPalette.Ink,
                costPos + new Vector3(0f, 0f, -0.016f), true);

            PrimitiveFactory.Text(transform, "NameText", DefaultCardTextSource.GetName(definition), 1.5f, ArtPalette.Ink,
                new Vector3(Width * 0.07f, Height * 0.5f - Height * 0.08f, -0.012f), true);

            var body = PrimitiveFactory.Text(transform, "EffectText", textSource.Describe(definition, baseCardFaceBonus), 1.1f, ArtPalette.Ink,
                new Vector3(0f, -Height * 0.27f, -0.012f), false);
            body.rectTransform.sizeDelta = new Vector2(Width * 0.84f, Height * 0.4f);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.overflowMode = TextOverflowModes.Overflow;

            ApplyImmediate(Vector3.zero, 0f, 1f);
        }

        /// <summary>손패 루트 기준 로컬 목표를 정한다(다음 프레임부터 부드럽게 이동).</summary>
        public void SetTarget(Vector3 localPosition, float rollDegrees, float scale)
        {
            targetPosition = localPosition;
            targetRoll = rollDegrees;
            targetScale = scale;
        }

        /// <summary>목표 없이 바로 놓는다(생성 직후 한 번).</summary>
        public void ApplyImmediate(Vector3 localPosition, float rollDegrees, float scale)
        {
            SetTarget(localPosition, rollDegrees, scale);
            transform.localPosition = localPosition;
            currentRoll = rollDegrees;
            transform.localRotation = Quaternion.Euler(0f, 0f, rollDegrees);
            transform.localScale = Vector3.one * scale;
        }

        public void SetHovered(bool value)
        {
            IsHovered = value;
            RefreshOutline();
        }

        public void SetSelected(bool value)
        {
            IsSelected = value;
            RefreshOutline();
        }

        public void SetFaceUp(bool faceUp) => targetYaw = faceUp ? 0f : 180f;

        /// <summary>사망 경고(§6.11): 비용 숫자를 Blood로. 어둡게 하지 않는다(낼 수 있는 카드).</summary>
        public void SetFatalWarning(bool fatal)
        {
            costText.color = fatal ? ArtPalette.Blood : (Color)ArtPalette.Ink;
        }

        private void RefreshOutline()
        {
            outline.SetActive(IsHovered || IsSelected);
        }

        private void Update()
        {
            var k = 1f - Mathf.Exp(-Follow * Time.unscaledDeltaTime);
            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPosition, k);
            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, k);
            currentRoll = Mathf.LerpAngle(currentRoll, targetRoll, k);
            transform.localRotation = Quaternion.Euler(0f, currentYaw, currentRoll);
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * targetScale, k);
        }
    }
}
