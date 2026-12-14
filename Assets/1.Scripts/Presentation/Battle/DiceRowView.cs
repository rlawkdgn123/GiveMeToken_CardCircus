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
            var half = (count - 1) * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var offset = new Vector3((i - half) * spacing, 0f, 0f);
                var worldPosition = transform.position + offset;

                var well = ArtResolver.CreateSlot(transform, ArtSlotKeys.DiceWell, catalog, offset + new Vector3(0f, 0.01f, 0f));
                well.transform.localScale = new Vector3(DieView.Size * 1.5f, 1f, DieView.Size * 1.5f);

                if (numbered)
                {
                    // 번호 명판: 우물 앞(-Z) 테이블 면에 눕힌 숫자. 순서는 고정(기획서 §3).
                    var label = PrimitiveFactory.Text(transform, $"Number{i + 1}", BigNumberFormat.ToText(i + 1), 3f, ArtPalette.Mustard,
                        offset + new Vector3(0f, 0.02f, -DieView.Size * 1.1f), true);
                    label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

                dice.Add(DieView.Create(transform, catalog, $"Die{i + 1}", worldPosition));
                faces.Add(null);
            }
        }

        /// <summary>각 주사위의 현재 여섯 면(최댓값 강조와 굴림 중 면 표시에 쓴다).</summary>
        public void SetFaces(int index, IReadOnlyList<BigInteger> dieFaces) => faces[index] = dieFaces;

        public void ShowUnknown()
        {
            foreach (var die in dice) die.ShowUnknown();
        }

        public void ShowValue(int index, BigInteger value) => dice[index].ShowValue(value, faces[index]);

        /// <summary>
        /// 카드 한 장을 낼 때의 굴림 연출. rolled는 굴린 눈(재굴림 반영 후), adjusted는 카드 효과 적용 후 값(같으면 변화 표시 없음),
        /// rerolls는 최솟값 재굴림 기록(없으면 null). onRerollStack(스택 전, 스택 후)는 재굴림 스택 표시를 갱신하는 콜백이다.
        /// 한 주사위 약 0.22초, 재굴림이 있으면 그 자리에서 약 0.5초 더 걸린다.
        /// </summary>
        public IEnumerator PlayCardRolls(IReadOnlyList<BigInteger> rolled, IReadOnlyList<BigInteger> adjusted,
            IReadOnlyList<DieReroll> rerolls, Action<int, int> onRerollStack = null, float perDie = 0.22f)
        {
            var finals = new BigInteger[dice.Count];
            for (var i = 0; i < dice.Count; i++)
            {
                var reroll = FindReroll(rerolls, i + 1);
                if (reroll.HasValue)
                {
                    yield return dice[i].Roll(reroll.Value.InitialFace, faces[i], perDie);
                    yield return dice[i].FlashMinimum();
                    onRerollStack?.Invoke(reroll.Value.StacksBefore, reroll.Value.StacksAfter);
                    yield return new WaitForSecondsRealtime(0.1f);
                    yield return dice[i].Roll(reroll.Value.FinalFace, faces[i], perDie);
                    finals[i] = reroll.Value.FinalFace;
                }
                else
                {
                    yield return dice[i].Roll(rolled[i], faces[i], perDie);
                    finals[i] = rolled[i];
                }
            }

            // 카드 효과로 값이 바뀐 주사위만 한 번 튀며 새 값으로 바꾼다.
            for (var i = 0; i < dice.Count && adjusted != null && i < adjusted.Count; i++)
            {
                if (adjusted[i] == finals[i]) continue;
                dice[i].ShowValue(adjusted[i], faces[i]);
                yield return dice[i].Pulse();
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

        private static DieReroll? FindReroll(IReadOnlyList<DieReroll> rerolls, int dieNumber)
        {
            if (rerolls == null) return null;
            foreach (var reroll in rerolls)
            {
                if (reroll.DieNumber == dieNumber) return reroll;
            }

            return null;
        }
    }
}
