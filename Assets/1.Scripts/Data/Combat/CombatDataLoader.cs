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
            if (data?.combatRules == null || data.enemies == null || data.generalBattleOrder == null || data.baseCard == null)
                throw new ArgumentException($"Combat balance asset '{asset.name}' is incomplete.", nameof(asset));

            var rules = data.combatRules;
            var setup = data.battleSetup;
            return new CombatData(
                new CombatRules(rules.startingHealth, rules.minimumLeverageTenths, rules.maximumLeverageTenths,
                    rules.leverageStepTenths, rules.overkillReward, rules.bossFaceBonus),
                new EnemyCatalog(data.enemies.Select(ToEnemy), data.generalBattleOrder.Select(ParseTier)),
                new CardDefinition(data.baseCard.id, data.baseCard.cost, data.baseCard.artKey,
                    data.baseCard.effects?.Select(ToEffect)),
                setup == null ? null : new BattleSetup(setup.startingDeckCount, setup.openingHandCount));
        }

        private static EnemyDefinition ToEnemy(EnemyData enemy)
        {
            return new EnemyDefinition(enemy.id, enemy.chapter, ParseTier(enemy.tier), enemy.manpower,
                enemy.cardsPerAction, enemy.attackDiceCount, enemy.attackFaces, enemy.artKey);
        }

        private static EnemyTier ParseTier(string tier)
        {
            if (!Enum.TryParse(tier, out EnemyTier parsed) || !Enum.IsDefined(typeof(EnemyTier), parsed))
                throw new ArgumentException($"Unknown enemy tier '{tier}'.");

            return parsed;
        }

        private static CardEffectDefinition ToEffect(EffectData effect)
        {
            return new CardEffectDefinition(effect.conditions?.Select(ToRule) ?? Enumerable.Empty<CardRuleDefinition>(),
                effect.results?.Select(ToRule) ?? Enumerable.Empty<CardRuleDefinition>());
        }

        private static CardRuleDefinition ToRule(CardRuleData rule)
        {
            return new CardRuleDefinition(rule.type, rule.parametersJson);
        }

        // JsonUtility populates these fields from the balance asset.
#pragma warning disable CS0649
        [Serializable]
        private sealed class BalanceData
        {
            public RulesData combatRules;
            public string[] generalBattleOrder;
            public EnemyData[] enemies;
            public CardData baseCard;
            public SetupData battleSetup;
        }

        [Serializable]
        private sealed class SetupData
        {
            public int startingDeckCount;
            public int openingHandCount;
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
        }

        [Serializable]
        private sealed class CardData
        {
            public string id;
            public int cost;
            public string artKey;
            public EffectData[] effects;
        }

        [Serializable]
        private sealed class EffectData
        {
            public CardRuleData[] conditions;
            public CardRuleData[] results;
        }

        [Serializable]
        private sealed class CardRuleData
        {
            public string type;
            public string parametersJson;
        }
#pragma warning restore CS0649
    }
}
