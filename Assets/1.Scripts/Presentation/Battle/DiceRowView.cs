using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Presentation.Art;
using Game.Presentation.Common;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// 주사위 한 줄(내 주사위 4개 또는 상대 주사위). 각 자리는 우물 + 번호 명판 + 주사위(ART_BIBLE §6.3).
    /// 굴림 연출 순서: 1번→4번 순서로 한 개씩(최솟값 재굴림이 있으면 그 자리에서 깜빡 → 스택 알림 → 다시 굴림).
    /// 규칙은 계산하지 않고, 호출하는 쪽이 BattleActionResult의 값을 그대로 넘긴다.
    /// </summary>
    public sealed class DiceRowView : MonoBehaviour
    {
        private readonly List<DieView> dice = new List<DieView>();
        private readonly List<IReadOnlyList<BigInteger>> faces = new List<IReadOnlyList<BigInteger>>();

        private readonly List<Transform> wells = new List<Transform>();
        private float slotSpacing;
        private BigNumberText stackText;
        private ArtSlotCatalog artCatalog;

        public int Count => dice.Count;
        public DieView DieAt(int index) => dice[index];

        public static DiceRowView Create(Transform parent, ArtSlotCatalog catalog, string name, Vector3 center,
            int count, float spacing, bool numbered)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var row = go.AddComponent<DiceRowView>();
            row.Build(catalog, count, spacing, numbered);
            return row;
        }

        private void Build(ArtSlotCatalog catalog, int count, float spacing, bool numbered)
        {
            artCatalog = catalog;
            slotSpacing = spacing;
            var half = (count - 1) * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var offset = new Vector3((i - half) * spacing, 0f, 0f);
                var worldPosition = transform.position + offset;

                var well = ArtResolver.CreateSlot(transform, ArtSlotKeys.DiceWell, catalog, offset + new Vector3(0f, 0.01f, 0f));
                wells.Add(well.transform);
                well.transform.localScale = new Vector3(DieView.Size * 1.5f, 1f, DieView.Size * 1.5f);

                if (numbered)
                {
                    var platePosition = offset + BattleLayout.NumberPlateOffset;
                    var plate = ModelMesh.Part(transform, "DieNumberPlate", MaterialLibrary.Lit(ArtPalette.Mustard, 0.4f),
                        m => m.Panel(0.18f, 1f));
                    plate.transform.localPosition = platePosition;
                    plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    plate.transform.localScale = new Vector3(0.40f, 0.36f, 0.015f);
                    var label = PrimitiveFactory.Text(transform, $"Number{i + 1}", BigNumberFormat.ToText(i + 1), 2.8f, ArtPalette.Ink,
                        platePosition + Vector3.up * 0.003f, true);
                    label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

                dice.Add(DieView.Create(transform, catalog, $"Die{i + 1}", worldPosition));
                faces.Add(null);
            }
        }

        /// <summary>적 공격 수가 바뀌면 빈 홈과 주사위를 함께 접고 남은 자리를 가운데로 맞춘다.</summary>
        public void SetOpponentCount(int count)
        {
            for (var i = 0; i < dice.Count; i++)
            {
                var visible = i < count;
                dice[i].gameObject.SetActive(visible);
                wells[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var x = (i - (count - 1) * 0.5f) * slotSpacing;
                wells[i].localPosition = new Vector3(x, 0.01f, 0f);
                dice[i].SetRestPosition(new Vector3(x, DieView.Size * 0.5f, 0f));
            }
        }

        /// <summary>각 주사위의 현재 여섯 면(최댓값 강조와 굴림 중 면 표시에 쓴다).</summary>
        public void SetFaces(int index, IReadOnlyList<BigInteger> dieFaces) => faces[index] = dieFaces;

        // 실제 런을 연결한 플레이어 줄에서만 호출한다. 샘플에 임의 스택을 표시하지 않는다.
        public void ShowRerollStack(int remaining)
        {
            if (stackText == null)
            {
                var anchor = PrimitiveFactory.Empty(transform, "RerollCounter").transform;
                anchor.position = BattleLayout.OnTable(BattleLayout.RerollStackSpot, BattleLayout.RerollStackHeight);
                anchor.rotation = Quaternion.Euler(CameraPose.BattlePitch, 0f, 0f);
                var counter = ArtResolver.CreateSlot(anchor, ArtSlotKeys.TableRerollStack, artCatalog);
                counter.transform.localScale = new Vector3(1.5f, 1f, 1f);
                PanelModels.AddTableStand(counter);
                var title = PrimitiveFactory.Text(anchor, "StackName", UiText.Get("battle.reroll.stack", "재굴림"),
                    1.9f, ArtPalette.BoneDim, new Vector3(0f, 0.25f, -0.02f), true);
                var width = title.GetPreferredValues(title.text).x;
                if (width > 1.22f) title.fontSize *= 1.22f / width;
                var label = PrimitiveFactory.Text(anchor, "Stacks", "", 4f, ArtPalette.Candle,
                    new Vector3(0f, -0.115f, -0.02f), true);
                stackText = label.gameObject.AddComponent<BigNumberText>();
            }
            stackText.Show(remaining, 7f, ArtPalette.Candle, maxWidth: 1.08f);
        }

        private IEnumerator Tick()
        {
            var start = stackText.transform.localPosition;
            yield return Tween.Run(0.14f, Ease.OutCubic,
                t => stackText.transform.localPosition = start + Vector3.up * (0.06f * (1f - t)));
            stackText.transform.localPosition = start;
        }

        public void ShowUnknown()
        {
            foreach (var die in dice) die.ShowUnknown();
        }

        public void ShowValue(int index, BigInteger value) => dice[index].ShowValue(value, faces[index]);

        /// <summary>
        /// 카드 한 장을 낼 때의 굴림 연출. rolled는 굴린 눈(재굴림 반영 후), adjusted는 카드 효과 적용 후 값(같으면 변화 표시 없음),
        /// rerolls는 최솟값 재굴림 기록(없으면 null). onRerollStack(스택 전, 스택 후)는 재굴림 스택 표시를 갱신하는 콜백이다.
        /// 주사위별로 차례대로 진행한다(N33): 굴림(재굴림 포함) → 카드 효과로 값이 바뀌면 그 주사위의 Candle 증감·값 교체·튐
        /// → afterDie(i)가 있으면 그 연출(예: 그 주사위의 타격 피해 표시)을 끝까지 기다린다.
        /// rolled 길이만큼(실제 굴린 주사위 1~k)만 다루고 굴리지 않은 주사위는 이전 값 그대로 둔다.
        /// 한 주사위 약 0.22초, 재굴림이 있으면 그 자리에서 약 0.25초 더 걸린다.
        /// </summary>
        public IEnumerator PlayCardRolls(IReadOnlyList<BigInteger> rolled, IReadOnlyList<BigInteger> adjusted,
            IReadOnlyList<DieReroll> rerolls, Action<int, int> onRerollStack = null, float perDie = 0.22f,
            Func<int, IEnumerator> afterDie = null)
        {
            for (var i = 0; i < dice.Count && i < rolled.Count; i++)
            {
                var rerolled = false;
                if (rerolls != null)
                {
                    foreach (var reroll in rerolls)
                    {
                        if (reroll.DieNumber != i + 1) continue;
                        yield return dice[i].Roll(reroll.InitialFace, faces[i], perDie);
                        yield return dice[i].FlashMinimum();
                        onRerollStack?.Invoke(reroll.StacksBefore, reroll.StacksAfter);
                        if (stackText != null) StartCoroutine(Tick());
                        yield return dice[i].Roll(reroll.FinalFace, faces[i], 0.18f);
                        rerolled = true;
                    }
                }
                if (!rerolled) yield return dice[i].Roll(rolled[i], faces[i], perDie);

                // 카드 효과로 이 주사위 값이 바뀌었으면 한 번 튀며 새 값으로 바꾼다.
                if (adjusted != null && i < adjusted.Count && adjusted[i] != rolled[i])
                {
                    FloatingText.Spawn(this, transform, BigNumberFormat.Signed(adjusted[i] - rolled[i]), ArtPalette.Candle,
                        dice[i].transform.position + Vector3.up * DieView.Size, CameraPose.BattlePitch, 2.8f, 0.55f);
                    dice[i].ShowValue(adjusted[i], faces[i]);
                    yield return dice[i].Pulse();
                }

                if (afterDie != null)
                {
                    var follow = afterDie(i);
                    if (follow != null) yield return follow;
                }
            }
        }

        /// <summary>값 목록을 순서대로 굴려 보인다(상대 주사위처럼 재굴림·효과가 없는 굴림).</summary>
        public IEnumerator PlayPlainRolls(IReadOnlyList<BigInteger> values, float perDie = 0.22f)
        {
            for (var i = 0; i < dice.Count && i < values.Count; i++)
            {
                yield return dice[i].Roll(values[i], faces[i], perDie);
            }
        }

        /// <summary>
        /// 적 덱 턴(N40)의 굴림: 낸 카드마다 그 카드의 눈(코어 EnemyCardPlay.Rolls)을 주사위 1번부터 k번까지 순서대로 굴려 보인다.
        /// 카드 사이에 짧은 간격을 둔다. 그 카드가 굴리지 않은 주사위는 이전 카드의 눈이 그대로 남는다.
        /// 카드별 비행·타격 숫자 연출은 이 뒤 단계(ART_BIBLE 6.4.2)에서 얹는다.
        /// </summary>
        public IEnumerator PlayEnemyCardRolls(IReadOnlyList<IReadOnlyList<BigInteger>> cardRolls, float perDie = 0.22f,
            float betweenCards = 0.15f)
        {
            for (var card = 0; card < cardRolls.Count; card++)
            {
                if (card > 0 && betweenCards > 0f) yield return new WaitForSecondsRealtime(betweenCards);
                yield return PlayPlainRolls(cardRolls[card], perDie);
            }
        }
    }
}
