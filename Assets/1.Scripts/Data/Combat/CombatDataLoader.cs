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
                hasPhase ? new BossPhase(phase.healthThresholdPercent, phase.cardsPerAction, phase.attackDiceCount) : null);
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
