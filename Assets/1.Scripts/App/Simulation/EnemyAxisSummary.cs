using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;

namespace Game.App.Simulation
{
    /// <summary>
    /// 적 행 하나의 난도 다섯 축(N40)을 보고서용 글로 만든다. 값은 데이터 행 상수 그대로(배율 없음).
    /// 덱 행이 없는 적(기존 공격 주사위)은 해당하는 축만 채우고 나머지는 「—」.
    /// </summary>
    public sealed class EnemyAxisSummary
    {
        /// <summary>축 1 주사위 수치(적 주사위 면).</summary>
        public string Dice { get; }

        /// <summary>축 2 카드 풀(적 덱 카드 id).</summary>
        public string Cards { get; }

        /// <summary>축 3 행동 패턴(3a 리필 모양 · 3b 카드 순서·연쇄 · 3c 장수 모양).</summary>
        public string Pattern { get; }

        /// <summary>축 4 행동 갯수(리필에 들어가는 K 값).</summary>
        public string Count { get; }

        /// <summary>축 5 적 턴 연속 제출 장수.</summary>
        public string Plays { get; }

        private EnemyAxisSummary(string dice, string cards, string pattern, string count, string plays)
        {
            Dice = dice;
            Cards = cards;
            Pattern = pattern;
            Count = count;
            Plays = plays;
        }

        public static EnemyAxisSummary Describe(EnemyDefinition enemy)
        {
            if (enemy == null) throw new ArgumentNullException(nameof(enemy));
            var deck = enemy.Deck;
            var phase = enemy.BossPhase;
            if (deck == null)
            {
                string dice = $"공격 {enemy.AttackDiceCount}개 {List(enemy.AttackFaces)}";
                string count = $"고정 {enemy.CardsPerAction}";
                if (phase != null)
                {
                    if (phase.AttackDiceCount != enemy.AttackDiceCount) dice += $" (전환 뒤 {phase.AttackDiceCount}개)";
                    if (phase.CardsPerAction != enemy.CardsPerAction) count += $" (전환 뒤 {phase.CardsPerAction})";
                }

                return new EnemyAxisSummary(dice, "— (공격 주사위)", "—", count, "—");
            }

            string pattern = $"{Name(deck.RefillShape)} · {Name(deck.Order)}" +
                string.Concat(deck.Chains.Select(chain => $" · 연쇄 {chain.From} → {chain.To}")) +
                $" · 장수 {(deck.PlaysPerTurn.Count == 1 ? "고정" : "순환")}";
            string counts = Refill(deck.RefillShape, deck.RefillValues);
            if (deck.PhaseRefill != null)
                counts += $" (전환 뒤 {Refill(deck.PhaseRefill.Shape, deck.PhaseRefill.Values)})";
            string plays = deck.PlaysPerTurn.Count == 1 ? deck.PlaysPerTurn[0].ToString() : List(deck.PlaysPerTurn);
            if (deck.PhasePlayBonus > 0)
                plays += $" (전환 뒤 +{deck.PhasePlayBonus})";

            return new EnemyAxisSummary(Faces(deck.DiceFaces), string.Join(" ", deck.CardIds), pattern, counts, plays);
        }

        /// <summary>같은 면 목록인 주사위끼리 묶는다(예 「4개 [..]」, 「1·3번 [..] · 2·4번 [..]」).</summary>
        private static string Faces(IReadOnlyList<IReadOnlyList<int>> dice)
        {
            var groups = Enumerable.Range(0, dice.Count)
                .GroupBy(index => List(dice[index]))
                .ToArray();
            if (groups.Length == 1)
                return $"{dice.Count}개 {groups[0].Key}";
            return string.Join(" · ", groups.Select(group => $"{string.Join("·", group.Select(index => index + 1))}번 {group.Key}"));
        }

        private static string Refill(EnemyRefillShape shape, IReadOnlyList<int> values) => shape switch
        {
            EnemyRefillShape.Fixed => $"고정 {values[0]}",
            EnemyRefillShape.Cycle => $"순환 {List(values)}",
            EnemyRefillShape.Decrease => $"감소 {values[0]} → {values[1]}",
            _ => throw new ArgumentOutOfRangeException(nameof(shape))
        };

        private static string Name(EnemyRefillShape shape) => shape switch
        {
            EnemyRefillShape.Fixed => "리필 고정",
            EnemyRefillShape.Cycle => "리필 순환",
            EnemyRefillShape.Decrease => "리필 감소",
            _ => throw new ArgumentOutOfRangeException(nameof(shape))
        };

        private static string Name(EnemyCardOrder order) => order switch
        {
            EnemyCardOrder.Shuffle => "섞음",
            EnemyCardOrder.DeckOrder => "덱 순서",
            _ => throw new ArgumentOutOfRangeException(nameof(order))
        };

        private static string List(IEnumerable<int> values) => "[" + string.Join(",", values) + "]";
    }
}
