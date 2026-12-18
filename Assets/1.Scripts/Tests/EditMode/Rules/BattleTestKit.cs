using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using NUnit.Framework;

namespace Game.Rules.Tests
{
    /// <summary>
    /// 전투 연결 테스트용 고정 데이터(T105 W3). Resources 없이 손으로 만든 전투 데이터라 헤드리스로 돈다.
    /// 카탈로그에는 기본 카드 10000·10100과 테스트가 넣은 카드가 들어가고, 시작 덱은 10000 ×3 + 10100 ×3(T120, 새 드로우 규칙), 시작 손패 4장이다.
    /// </summary>
    internal static class BattleKit
    {
        public const int StartingHealth = 30;

        /// <summary>규칙 30·레버리지 1.0~5.0(0.1 단계)·오버킬 보상 5·보스 강화 2, 모든 등급 적 행이 인력 1000인 전투 데이터.</summary>
        public static CombatData Combat(params CardDefinition[] extraCards) => Combat(null, extraCards);

        /// <summary>enemies를 주면 그 적 행으로 카탈로그를 만든다(일반 전투 순서는 Easy 하나).</summary>
        public static CombatData Combat(IEnumerable<EnemyDefinition> enemies, params CardDefinition[] extraCards)
        {
            var rows = enemies ?? Enum.GetValues(typeof(EnemyTier)).Cast<EnemyTier>().Select(tier =>
                new EnemyDefinition($"enemy-{tier}", 1, tier, 1000, 3, 1, new[] { 1, 1, 1, 1, 1, 1 }));
            var cards = new List<CardDefinition> { TestCards.C10000(), TestCards.C10100() };
            cards.AddRange(extraCards);
            return new CombatData(new CombatRules(StartingHealth, 10, 50, 1, 5, 2), new EnemyCatalog(rows, new[] { EnemyTier.Easy }),
                cards, new BattleSetup(new[] { "10000", "10000", "10000", "10100", "10100", "10100" }, 4));
        }

        /// <summary>
        /// 덱 순서 그대로 뽑는 전투 시작(shuffleDeck = false, T122). 전투 시작 섞기는 전투 난수를 쓰므로 고정 순서·고정 난수열이 필요한 테스트는
        /// BattleState.Start 대신 이것을 쓴다. 섞기 자체의 테스트(DrawRuleTests)만 BattleState.Start를 직접 부른다.
        /// </summary>
        public static BattleState Start(CombatData balance, EnemyDefinition enemy, IEnumerable<SixSidedDie> dice, Random random,
            int leverageTenths, BigInteger? startingHealth = null, BigInteger baseCardFaceBonus = default,
            IEnumerable<CardDefinition> deck = null, int startingRerollStacks = 0, bool grantsVictoryReward = true,
            Func<string, CardDefinition> enemyCards = null) =>
            BattleState.Start(balance, enemy, dice, random, leverageTenths, startingHealth, baseCardFaceBonus, deck, startingRerollStacks,
                grantsVictoryReward, enemyCards, shuffleDeck: false);

        /// <summary>주사위 4개 모두 한 값만 나오는 플레이어 주사위.</summary>
        public static SixSidedDie[] FlatDice(int value) => FlatDice(value, value, value, value);

        public static SixSidedDie[] FlatDice(params int[] values) =>
            values.Select(value => new SixSidedDie(Enumerable.Repeat(value, SixSidedDie.FaceCount))).ToArray();

        /// <summary>공격 주사위 적(덱 없음): 면은 모두 face, 한 번에 diceCount개를 굴린다.</summary>
        public static EnemyDefinition DiceEnemy(int manpower, int count, int face = 1, int diceCount = 1,
            BossPhase phase = null, EnemyTier tier = EnemyTier.Easy) =>
            new EnemyDefinition("enemy-test", 1, tier, manpower, count, diceCount, Enumerable.Repeat(face, 6), bossPhase: phase);

        /// <summary>
        /// 적 덱 행: 모든 면이 face인 주사위 4개, 카드 id 목록(덱 순서), 리필 고정 refill, 한 턴 plays장.
        /// </summary>
        public static EnemyDeckSpec DeckSpec(int face, string[] cardIds, int refill, int plays = 1, int phasePlayBonus = 0) =>
            new EnemyDeckSpec(Enumerable.Range(0, 4).Select(_ => Enumerable.Repeat(face, 6)), cardIds, EnemyCardOrder.DeckOrder,
                EnemyRefillShape.Fixed, new[] { refill }, new[] { plays }, phasePlayBonus: phasePlayBonus);

        public static EnemyDefinition DeckEnemy(int manpower, EnemyDeckSpec deck, BossPhase phase = null) =>
            new EnemyDefinition("enemy-deck-test", 1, phase == null ? EnemyTier.Easy : EnemyTier.Boss, manpower, 3, 1,
                new[] { 1, 1, 1, 1, 1, 1 }, bossPhase: phase, bossOf: phase == null ? 0 : 1, deck: deck);
    }

    /// <summary>지정한 순서대로 값을 돌려주는 난수(남거나 모자라면 테스트가 잡는다). 값은 0 이상 maxValue 미만이어야 한다.</summary>
    internal sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> values;
        public List<int> Bounds { get; } = new List<int>();
        public int CallCount => Bounds.Count;
        public int Remaining => values.Count;

        /// <summary>난수를 뽑기 직전에 부른다(그 시점의 전투 상태를 검사할 때).</summary>
        public Action OnNext { get; set; }

        public ScriptedRandom(params int[] values) => this.values = new Queue<int>(values);

        public override int Next(int maxValue)
        {
            OnNext?.Invoke();
            Bounds.Add(maxValue);
            Assert.That(values.Count, Is.Positive, "Unexpected random draw.");
            int value = values.Dequeue();
            Assert.That(value, Is.GreaterThanOrEqualTo(0).And.LessThan(maxValue));
            return value;
        }
    }

    /// <summary>늘 같은 값(기본 0)을 돌려주는 난수. 모든 면이 같은 주사위 전투처럼 난수 순서가 결과에 영향이 없을 때 쓴다.</summary>
    internal sealed class ConstantRandom : Random
    {
        private readonly int value;
        public int CallCount { get; private set; }

        public ConstantRandom(int value = 0) => this.value = value;

        public override int Next(int maxValue)
        {
            CallCount++;
            return Math.Min(value, maxValue - 1);
        }
    }
}
