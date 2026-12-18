using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using TMPro;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 전투 카드의 주사위 칸 줄(ART_BIBLE §6.13): 카드 아래 모서리에 1~k번 작은 칸을 가로로 놓는다. 칸마다 번호 + 종류 도형
    /// (공 = Blood 칼날 삼각, 수 = Teal 방패). k칸만 만든다. 굴림 방식이 큰 값·작은 값이면 칸 위에 「큰 값 n」「작은 값 n」(n = Roll.Count).
    /// 재생 중에는 지금 처리하는 칸이 Candle로 빛나고(SetActive), 재사용이면 「재사용」 표식(MarkReuse), 적이 죽어 중단되면 남은 칸이 가라앉는다(SinkAfter).
    /// 카드 모델 값(CardDefinition.Dice)만 읽고 규칙은 계산하지 않는다.
    /// </summary>
    public sealed class CardDieStripView
    {
        private const float CellWidth = 0.2f;
        private const float CellHeight = 0.26f;
        private const float CellStep = 0.22f;

        private sealed class Cell
        {
            public int Number;
            public GameObject Glow;
            public GameObject Dim;
            public GameObject ReuseTag;
        }

        private readonly List<Cell> cells = new List<Cell>();

        /// <summary>주사위 칸 수(= 카드 주사위 수 k).</summary>
        public int Count => cells.Count;

        public static CardDieStripView Build(Transform card, CardDefinition definition)
        {
            var strip = new CardDieStripView();
            var count = definition.Dice.Count;
            for (var i = 0; i < count; i++)
            {
                // 오른쪽 끝을 맞춰 왼쪽으로 늘어놓는다(옛 대상 주사위 표시와 같은 자리).
                var position = new Vector3(0.62f - (count - 1 - i) * CellStep, -0.015f, -0.02f);
                strip.AddCell(card, definition.Dice[i], position);
            }

            return strip;
        }

        private void AddCell(Transform card, CardDie die, Vector3 position)
        {
            var cell = new Cell { Number = die.Number };

            cell.Glow = ModelMesh.Part(card, "DieCellGlow", MaterialLibrary.Unlit(ArtPalette.Candle), m => m.Panel(0.05f, 0f));
            cell.Glow.transform.localPosition = position + Vector3.forward * 0.001f;
            cell.Glow.transform.localScale = new Vector3(CellWidth + 0.05f, CellHeight + 0.05f, 1f);
            cell.Glow.SetActive(false);

            var body = ModelMesh.Part(card, "DieCell", MaterialLibrary.Unlit(ArtPalette.Bone), m => m.Panel(0.05f, 0f));
            body.transform.localPosition = position;
            body.transform.localScale = new Vector3(CellWidth, CellHeight, 1f);

            PrimitiveFactory.Text(card, "DieCellNumber", BigNumberFormat.ToText(die.Number), 1.3f, ArtPalette.Ink,
                position + new Vector3(0f, 0.062f, -0.004f), true);
            var glyphPosition = position + new Vector3(0f, -0.055f, -0.004f);
            if (die.Kind == CardDieKind.Attack) KindGlyphs.Blade(card, "DieCellBlade", ArtPalette.Blood, glyphPosition, 0.1f);
            else KindGlyphs.Shield(card, "DieCellShield", ArtPalette.Teal, glyphPosition, 0.1f);

            var mode = die.Roll.Mode;
            if (mode == CardRollMode.MaxOf || mode == CardRollMode.MinOf)
            {
                var text = mode == CardRollMode.MaxOf
                    ? UiText.Format("battle.card.roll.maxOf", "큰 값 {0}", BigNumberFormat.ToText(die.Roll.Count))
                    : UiText.Format("battle.card.roll.minOf", "작은 값 {0}", BigNumberFormat.ToText(die.Roll.Count));
                AddTag(card, "DieRollMode", text, ArtPalette.Bone, position + new Vector3(0f, 0.2f, -0.004f));
            }

            cell.ReuseTag = AddTag(card, "DieReuse", UiText.Get("battle.card.reuse", "재사용"), ArtPalette.Mustard,
                position + new Vector3(0f, 0.34f, -0.004f));
            cell.ReuseTag.SetActive(false);

            cell.Dim = ModelMesh.Part(card, "DieCellDim",
                MaterialLibrary.Unlit(ArtPalette.WithAlpha(ArtPalette.Void, 0.6f), null, true), m => m.Panel(0.05f, 0f));
            cell.Dim.transform.localPosition = position + Vector3.back * 0.008f;
            cell.Dim.transform.localScale = new Vector3(CellWidth, CellHeight, 1f);
            cell.Dim.SetActive(false);

            cells.Add(cell);
        }

        // 작은 글자 표식: 바탕 판 + Ink 글자. 판 폭은 글자 폭에 맞춘다(칸 간격 안에서 줄이기).
        private static GameObject AddTag(Transform card, string name, string text, Color32 backColor, Vector3 position)
        {
            var root = PrimitiveFactory.Empty(card, name, position);
            var label = PrimitiveFactory.Text(root.transform, "Text", text, 0.9f, ArtPalette.Ink, Vector3.back * 0.003f, true);
            var width = label.GetPreferredValues(text).x;
            const float maxWidth = CellStep * 1.5f;
            if (width > maxWidth) label.fontSize *= maxWidth / width;
            width = Mathf.Min(width, maxWidth);
            var back = ModelMesh.Part(root.transform, "TagBack", MaterialLibrary.Unlit(backColor), m => m.Panel(0.3f, 0f));
            back.transform.localScale = new Vector3(width + 0.06f, 0.1f, 1f);
            return root;
        }

        private Cell Find(int dieNumber) => cells.Find(cell => cell.Number == dieNumber);

        /// <summary>지금 처리하는 칸을 Candle로 빛낸다. 0이면 모두 끈다.</summary>
        public void SetActive(int dieNumber)
        {
            foreach (var cell in cells) cell.Glow.SetActive(cell.Number == dieNumber);
        }

        /// <summary>재사용(Pass ≥ 1)이 시작될 때 그 칸에 「재사용」 표식을 켠다.</summary>
        public void MarkReuse(int dieNumber)
        {
            var cell = Find(dieNumber);
            if (cell != null) cell.ReuseTag.SetActive(true);
        }

        /// <summary>적 인력이 0이 되어 중단되면 마지막으로 처리한 칸 뒤의 칸들을 BoneDim으로 가라앉힌다.</summary>
        public void SinkAfter(int lastDieNumber)
        {
            foreach (var cell in cells) cell.Dim.SetActive(cell.Number > lastDieNumber);
        }
    }
}
