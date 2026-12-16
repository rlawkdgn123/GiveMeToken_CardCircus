using System;
using System.Linq;
using Game.Core.Combat;
using UnityEngine;

namespace Game.Data.Combat
{
    public static class CombatDataLoader
    {
        private const string DefaultResource = "CardCircus/CombatBalance";

        public static CombatData LoadDefault()
        {
            var asset = Resources.Load<TextAsset>(DefaultResource);
            if (asset == null)
                throw new InvalidOperationException($"Combat balance resource '{DefaultResource}' was not found.");

            return Load(asset);
        }

        public static CombatData Load(TextAsset asset)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            var data = JsonUtility.FromJson<BalanceData>(asset.text);
            if (data?.combatRules == null || data.enemies == null || data.generalBattleOrder == null)
                throw new ArgumentException($"Combat balance asset '{asset.name}' is incomplete.", nameof(asset));

            var baseCard = ReadBaseCard(asset);

            var rules = data.combatRules;
            var setup = data.battleSetup;
            var rewards = data.bossRewards;
            return new CombatData(
                new CombatRules(rules.startingHealth, rules.minimumLeverageTenths, rules.maximumLeverageTenths,
                    rules.leverageStepTenths, rules.overkillReward, rules.bossFaceBonus),
                new EnemyCatalog(data.enemies.Select(ToEnemy), data.generalBattleOrder.Select(ParseTier)),
                baseCard,
                setup == null ? null : new BattleSetup(setup.startingDeckCount, setup.openingHandCount),
                rewards == null ? null : new BossRewardSettings(rewards.rerollStacks, rewards.innovationChoices));
        }

        private static EnemyDefinition ToEnemy(EnemyData enemy)
        {
            var phase = enemy.bossPhase;
            // JsonUtility can materialize an omitted nested object with all fields set to zero.
            var hasPhase = phase != null &&
                (phase.healthThresholdPercent != 0 || phase.cardsPerAction != 0 || phase.attackDiceCount != 0);
            return new EnemyDefinition(enemy.id, enemy.chapter, ParseTier(enemy.tier), enemy.manpower,
                enemy.cardsPerAction, enemy.attackDiceCount, enemy.attackFaces, enemy.artKey,
                hasPhase ? new BossPhase(phase.healthThresholdPercent, phase.cardsPerAction, phase.attackDiceCount) : null,
                enemy.bossOf, enemy.nameId, ToDeck(enemy.id, enemy.enemyDeck));
        }

        // N40 적 덱 행: 다섯 축을 각자 독립 필드로 읽는다. JsonUtility는 빠진 객체도 빈 값으로 채우므로 카드 목록이 있을 때만 덱 행.
        private static EnemyDeckSpec ToDeck(string enemyId, EnemyDeckData deck)
        {
            if (deck?.cards == null || deck.cards.Length == 0)
                return null;
            try
            {
                var chains = (deck.chains ?? Array.Empty<ChainData>()).Select(chain => new EnemyChain(chain.from, chain.to));
                var phaseRefill = string.IsNullOrEmpty(deck.phaseRefill)
                    ? null
                    : EnemyRefillPattern.Create(ParseEnum<EnemyRefillShape>(deck.phaseRefill), deck.phaseCounts ?? Array.Empty<int>());
                return new EnemyDeckSpec(
                    (deck.dice ?? Array.Empty<DieData>()).Select(die => (System.Collections.Generic.IEnumerable<int>)(die?.faces ?? Array.Empty<int>())),
                    deck.cards,
                    ParseEnum<EnemyCardOrder>(deck.order),
                    ParseEnum<EnemyRefillShape>(deck.refill),
                    deck.counts ?? Array.Empty<int>(),
                    deck.plays ?? Array.Empty<int>(),
                    chains, deck.phasePlayBonus, phaseRefill);
            }
            catch (Exception exception) when (exception is ArgumentException)
            {
                throw new ArgumentException($"Enemy '{enemyId}' has an invalid enemyDeck row: {exception.Message}", exception);
            }
        }

        private static T ParseEnum<T>(string value) where T : struct, Enum
        {
            if (!Enum.TryParse(value, out T parsed) || !Enum.IsDefined(typeof(T), parsed))
                throw new ArgumentException($"Unknown {typeof(T).Name} '{value}'.");
            return parsed;
        }

        private static EnemyTier ParseTier(string tier)
        {
            if (!Enum.TryParse(tier, out EnemyTier parsed) || !Enum.IsDefined(typeof(EnemyTier), parsed))
                throw new ArgumentException($"Unknown enemy tier '{tier}'.");

            return parsed;
        }

        /// <summary>기본 카드도 상점 카드와 같은 형식(CARD_SET_1 3절: dice 1, 1번 단계 hit factor 1)으로 읽는다.</summary>
        private static CardDefinition ReadBaseCard(TextAsset asset)
        {
            string context = $"Combat balance '{asset.name}' baseCard";
            var root = CardJsonReader.ParseObject(asset.text, context);
            var card = CardJsonReader.ReadDefinition(CardJsonReader.GetObject(root, "baseCard", context), context);
            if (!card.HasEffect)
                throw new ArgumentException($"{context}: the base card needs at least one step.", nameof(asset));
            return card;
        }

        // JsonUtility populates these fields from the balance asset.
#pragma warning disable CS0649
        [Serializable]
        private sealed class BalanceData
        {
            public RulesData combatRules;
            public string[] generalBattleOrder;
            public EnemyData[] enemies;
            public SetupData battleSetup;
            public BossRewardsData bossRewards;
        }

        [Serializable]
        private sealed class SetupData
        {
            public int startingDeckCount;
            public int openingHandCount;
        }

        [Serializable]
        private sealed class BossRewardsData
        {
            public int rerollStacks;
            public int innovationChoices;
        }

        [Serializable]
        private sealed class RulesData
        {
            public int startingHealth;
            public int minimumLeverageTenths;
            public int maximumLeverageTenths;
            public int leverageStepTenths;
            public int overkillReward;
            public int bossFaceBonus;
        }

        [Serializable]
        private sealed class EnemyData
        {
            public string id;
            public int chapter;
            public string tier;
            public int manpower;
            public int cardsPerAction;
            public int attackDiceCount;
            public int[] attackFaces;
            public string artKey;
            public BossPhaseData bossPhase;
            public int bossOf;      // 보스 행: 어느 챕터의 보스인가(T86). 0이면 chapter와 같음
            public string nameId;   // 이름·설명 문자열 키 id. 비우면 id
            public EnemyDeckData enemyDeck; // N40 적 카드 덱(없으면 기존 공격 주사위)
        }

        // 다섯 축(N40): 1 dice, 2 cards, 3 order·chains·refill(모양), 4 counts(리필 K 값), 5 plays(턴당 연속 제출).
        [Serializable]
        private sealed class EnemyDeckData
        {
            public DieData[] dice;
            public string[] cards;
            public string order;
            public ChainData[] chains;
            public string refill;
            public int[] counts;
            public int[] plays;
            public int phasePlayBonus;
            public string phaseRefill;
            public int[] phaseCounts;
        }

        [Serializable]
        private sealed class DieData
        {
            public int[] faces;
        }

        [Serializable]
        private sealed class ChainData
        {
            public string from;
            public string to;
        }

        [Serializable]
        private sealed class BossPhaseData
        {
            public int healthThresholdPercent;
            public int cardsPerAction;
            public int attackDiceCount;
        }

#pragma warning restore CS0649
    }
}
