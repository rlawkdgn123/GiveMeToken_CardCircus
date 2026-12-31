using BigInteger = System.Numerics.BigInteger;
using System.Collections.Generic;
using System.Linq;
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
        public const float Thickness = 0.02f;

        private const float Follow = 14f;

        private Vector3 targetPosition;
        private float targetRoll;
        private float targetScale = 1f;
        private float targetYaw;
        private float currentYaw;
        private float currentRoll;

        private GameObject outline;
        private CardDieStripView diceStrip;
        private TextMeshPro costText;
        private GameObject warning;
        private GameObject dim;

        public CardDefinition Definition { get; private set; }
        /// <summary>실제 전투 카드(없으면 샘플·미리보기용).</summary>
        public BattleCard Card { get; private set; }
        /// <summary>주사위 칸 줄(공·수 도형, 굴림 방식, 재사용 표식). 카드 재생 때 칸을 빛내고 표식을 켠다.</summary>
        public CardDieStripView DiceStrip => diceStrip;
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
            KeywordTips.Bind(gameObject,definition);
            Card = card;

            var box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(Width, Height, Thickness);
            box.center = new Vector3(0f, 0f, Thickness * 0.5f);

            var edge = ModelMesh.Part(transform, "CardEdge", MaterialLibrary.Lit(ArtPalette.Rail), m => m.Panel(0.04f, 1f));
            edge.transform.localScale = new Vector3(Width, Height, Thickness);
            var back = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardBackBattle, catalog, Vector3.forward * (Thickness + 0.001f));
            back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            back.transform.localScale = new Vector3(Width, Height, 1f);
            outline = ModelMesh.Part(transform, "CardGlow", MaterialLibrary.Unlit(ArtPalette.Candle), m => m.Panel(0.04f, 0f));
            outline.transform.localScale = new Vector3(Width + 0.08f, Height + 0.08f, 1f);
            outline.transform.localPosition = Vector3.back * 0.0005f;
            outline.SetActive(false);

            var face = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardFaceBattle, catalog, new Vector3(0f, 0f, -0.002f));
            face.transform.localScale = new Vector3(Width, Height, 1f);

            var art = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardArt, catalog, new Vector3(0f, Height * 0.15f, -0.006f));
            art.transform.localScale = new Vector3(Width * 0.88f, Height * 0.38f, 1f);

            if (art.FillKind == ArtFillKind.Placeholder)
            {
                var symbol = PrimitiveFactory.Empty(transform, "Symbol", art.transform.localPosition + Vector3.back * 0.006f);
                BattleCardArt.AddSymbol(symbol.transform, definition.IsBasic);
                if (definition.IsBasic)
                {
                    // 옛 Damage.Dice[0]: 공(Attack) 주사위 번호. 공 주사위가 없으면(10100 수) 1.
                    var attackDie = definition.Dice.FirstOrDefault(die => die.Kind == CardDieKind.Attack);
                    var number = attackDie != null ? attackDie.Number : 1;
                    PrimitiveFactory.Text(symbol.transform, "DieNumber", BigNumberFormat.ToText(number), 3.1f,
                        ArtPalette.Ink, Vector3.back * 0.01f, true);
                    if (baseCardFaceBonus > 0)
                    {
                        var mark = ArtResolver.CreateSlot(symbol.transform, ArtSlotKeys.CardBasePlusMark, catalog,
                            new Vector3(0.41f, 0f, 0f));
                        mark.transform.localScale = new Vector3(0.33f, 0.28f, 1f);
                        Fit(PrimitiveFactory.Text(symbol.transform, "Bonus", BigNumberFormat.Signed(baseCardFaceBonus),
                            1.8f, ArtPalette.Ink, mark.transform.localPosition + Vector3.back * 0.01f, true), 0.3f);
                    }
                }
            }
            diceStrip = CardDieStripView.Build(transform, definition);
            var costPos = new Vector3(-Width * 0.5f + Width * 0.15f, Height * 0.5f - Height * 0.08f, -0.01f);
            var cost = ArtResolver.CreateSlot(transform, ArtSlotKeys.CardCost, catalog, costPos);
            cost.transform.localScale = Vector3.one * (Width * 0.22f);

            costText = PrimitiveFactory.Text(transform, "CostText", BigNumberFormat.ToText(definition.Cost), 2.2f, ArtPalette.Ink,
                costPos + new Vector3(0f, 0f, -0.016f), true);

            Fit(costText, 0.27f);
            warning = PrimitiveFactory.Empty(transform, "FatalWarning");
            var rim = PrimitiveFactory.Cylinder(warning.transform, "CostRim", 0.38f, 0.002f,
                MaterialLibrary.Unlit(ArtPalette.Blood), costPos + Vector3.forward * 0.002f);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var iconPos = costPos + new Vector3(0.13f, -0.39f, -0.016f);
            var icon = ArtResolver.CreateSlot(warning.transform, ArtSlotKeys.UiIconWarning, catalog, iconPos);
            icon.transform.localScale = Vector3.one * 0.28f;
            PrimitiveFactory.Text(warning.transform, "Alert", "!", 1.6f, ArtPalette.Bone,
                iconPos + new Vector3(0f, -0.035f, -0.008f), true);
            warning.SetActive(false);
            Fit(PrimitiveFactory.Text(transform, "NameText", DefaultCardTextSource.GetName(definition), 1.5f, ArtPalette.Ink,
                new Vector3(Width * 0.07f, Height * 0.5f - Height * 0.08f, -0.012f), true), Width * 0.65f);

            var body = PrimitiveFactory.Text(transform, "EffectText", textSource.Describe(definition, baseCardFaceBonus), 1.35f, ArtPalette.Ink,
                new Vector3(0f, -Height * 0.255f, -0.012f), false);
            // 칩 하단 -0.105와 아래 테두리 사이에 고정한다. 문구를 자르지 않고 크기부터 맞춘다.
            body.alignment = TextAlignmentOptions.Top;
            body.rectTransform.sizeDelta = new Vector2(Width * 0.88f, Height * 0.37f);
            BalanceTwoLines(body);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.fontSizeMin = 1.05f;
            body.fontSizeMax = 1.35f;
            body.enableAutoSizing = true;
            body.ForceMeshUpdate(true);
            if (body.isTextOverflowing)
            {
                // 글꼴 하한에서도 넘치는 여러 줄 문구에만 TMP의 줄 간격 축소를 허용한다.
                body.fontSizeMax = body.fontSizeMin;
                body.lineSpacingAdjustment = -18f;
                body.fontSizeMin = 0.74f;
                body.ForceMeshUpdate(true);
            }

            if (card != null && (card.Preservation > 0 || card.Retentions > 0))
            {
                var mark = PrimitiveFactory.Text(transform, "Preservation", $"보존 {card.Preservation} · 유지 {card.Retentions}",
                    1.3f, ArtPalette.Candle, new Vector3(0f, Height * 0.5f + 0.13f, -0.032f), true); // 그림의 주사위 번호와 겹치지 않게 카드 위 꼬리표로 단다
                PanelModels.Create(transform, "PreservationPlate", new Vector2(Width * 0.92f, 0.24f),
                    new Vector3(0f, Height * 0.5f + 0.13f, -0.012f), ArtPalette.Soot, 0.03f);
                Fit(mark, Width * 0.82f);
            }

            dim = ModelMesh.Part(transform, "DisabledCard", MaterialLibrary.Unlit(
                ArtPalette.WithAlpha(ArtPalette.Void, 0.4f), null, true), m => m.Panel(0.04f, 0f));
            dim.transform.localScale = new Vector3(Width, Height, 1f);
            dim.transform.localPosition = Vector3.back * 0.045f;
            dim.SetActive(false);
            ApplyImmediate(Vector3.zero, 0f, 1f);
        }

        public void ShowPayableCost(int cost)
        {
            if (cost == Definition.Cost) return;
            costText.text = BigNumberFormat.ToText(cost);
            Fit(costText, 0.27f);
        }

        public void SetSupported(bool supported) => dim.SetActive(!supported);

        // 한글 음절 단위 자동 줄바꿈 전에 두 줄로 들어가는 어절 경계를 찾는다.
        private static void BalanceTwoLines(TextMeshPro label)
        {
            var text = label.text;
            if (string.IsNullOrEmpty(text) || text.Contains("\n") || text.Contains("<")) return;
            var width = label.rectTransform.sizeDelta.x;
            var space = label.GetPreferredValues(" ").x;
            var full = label.GetPreferredValues(text).x;
            if (full <= width || full > width * 2f + space) return;

            var split = -1;
            var best = float.PositiveInfinity;
            for (var i = 1; i < text.Length - 1; i++)
            {
                if (text[i] != ' ') continue;
                var left = label.GetPreferredValues(text.Substring(0, i)).x;
                if (left > width) break;
                var right = label.GetPreferredValues(text.Substring(i + 1)).x;
                var difference = Mathf.Abs(left - right);
                if (right > width || difference >= best) continue;
                best = difference;
                split = i;
            }
            // TMP의 측정용 버퍼에 마지막 후보 대신 실제 표시 문구를 남긴다.
            label.SetText(split < 0 ? text : text.Substring(0, split) + "\n" + text.Substring(split + 1));
        }

        private static void Fit(TextMeshPro label, float width)
        {
            var needed = label.GetPreferredValues(label.text).x;
            if (needed > width) label.fontSize *= width / needed;
        }

        // 주사위 칸 줄(공·수 도형, 굴림 방식)은 CardDieStripView가 만든다.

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
            warning.SetActive(fatal);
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
