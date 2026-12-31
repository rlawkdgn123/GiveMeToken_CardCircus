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

        public void ShowReady()
        {
            for (int i = 0; i < dice.Count; i++) dice[i].ShowReady(faces[i], i);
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

        /// <summary>그 주사위(1~)의 머리 위 기준점(월드). 타격 숫자·팝업이 뜨는 자리.</summary>
        public Vector3 DieTop(int dieNumber) =>
            dice[dieNumber - 1].transform.position + Vector3.up * (DieView.Size + 0.45f);

        /// <summary>
        /// 카드 주사위 사용 1회(코어 CardDieUse)의 굴림 연출(T105, ART_BIBLE §6.13).
        /// ① 처음 굴림: Rolls의 값을 차례로 굴린다(「n번 굴려 고르기」면 n번, 고른 값 = 재굴림 전 첫 값 또는 RawValue으로 멈추고 한 번 튐).
        /// 재굴림 특전(perk)이 걸린 굴림이면 최솟값 → 깜빡 → 스택 알림 → 다시 굴림 ② 카드 효과 재굴림(Rerolls): 재굴림 전 값을 잠깐 보인 뒤
        /// 그 재굴림의 Rolls를 굴려 After로 멈춘다 ③(별도 메서드) 원래 눈과 지금 눈이 다르면 Candle 증감 팝업 + 값 교체 + 튐.
        /// 결과(피해·방어도) 표시는 호출하는 쪽이 이어서 한다. pace는 빠르게 넘기기 배율(1 = 보통, 작을수록 빠름).
        /// 평가기는 before 단계 사건(예: 방어도 차감)을 그 주사위의 사용 항목보다 먼저 기록하므로(규칙 순서는 굴림 → before → 결과),
        /// 호출하는 쪽이 굴림(①②, 이 메서드)과 보정 표시(③, <see cref="PlayUseAdjust"/>)를 나눠 부른다.
        /// </summary>
        public IEnumerator PlayUseRolls(CardDieUse use, PerkRerollQueue perk, Action<int, int> onRerollStack, float pace = 1f)
        {
            var index = use.DieNumber - 1;
            if (index < 0 || index >= dice.Count) yield break;
            var die = dice[index];
            var perDie = 0.22f * pace;
            var picks = use.Rolls.Count;

            for (var r = 0; r < picks; r++)
                yield return RollOne(index, use.Rolls[r], perk, onRerollStack, picks > 1 ? perDie * 0.7f : perDie, pace);
            if (picks > 1)
            {
                // 고른 값으로 멈춘다(재굴림이 있었다면 재굴림 전 첫 값이 처음 고른 눈이다).
                die.ShowValue(use.RerollCount > 0 ? use.Rerolls[0].Before : use.RawValue, faces[index]);
                yield return die.Pulse();
            }

            foreach (var reroll in use.Rerolls)
            {
                die.ShowValue(reroll.Before, faces[index]);
                yield return die.FlashMinimum();
                yield return new WaitForSecondsRealtime(0.1f * pace);
                for (var r = 0; r < reroll.Rolls.Count; r++)
                    yield return RollOne(index, reroll.Rolls[r], perk, onRerollStack, reroll.Rolls.Count > 1 ? perDie * 0.7f : perDie, pace);
                die.ShowValue(reroll.After, faces[index]);
            }
        }

        /// <summary>③ 원래 눈(RawValue)과 지금 눈(FinalValue)이 다르면 Candle 증감 팝업 + 값 교체 + 튐(before 효과가 바꾼 눈).</summary>
        public IEnumerator PlayUseAdjust(CardDieUse use)
        {
            var index = use.DieNumber - 1;
            if (index < 0 || index >= dice.Count || use.FinalValue == use.RawValue) yield break;
            FloatingText.Spawn(this, transform, BigNumberFormat.Signed(use.FinalValue - use.RawValue), ArtPalette.Candle,
                DieTop(use.DieNumber), CameraPose.BattlePitch, 2.8f, 0.55f);
            dice[index].ShowValue(use.FinalValue, faces[index]);
            yield return dice[index].Pulse();
        }

        // 한 번 굴림. 재굴림 특전 기록이 이 굴림의 것이면 처음 눈 → 최솟값 깜빡 → 스택 알림 → 최종 눈 순서로 보인다.
        private IEnumerator RollOne(int index, BigInteger value, PerkRerollQueue perk, Action<int, int> onRerollStack,
            float duration, float pace)
        {
            if (perk != null && perk.TryTake(index + 1, value, out var stack))
            {
                yield return dice[index].Roll(stack.InitialFace, faces[index], duration);
                yield return dice[index].FlashMinimum();
                onRerollStack?.Invoke(stack.StacksBefore, stack.StacksAfter);
                if (stackText != null) StartCoroutine(Tick());
                yield return dice[index].Roll(stack.FinalFace, faces[index], 0.18f * pace);
            }
            else
            {
                yield return dice[index].Roll(value, faces[index], duration);
            }
        }
    }
}
