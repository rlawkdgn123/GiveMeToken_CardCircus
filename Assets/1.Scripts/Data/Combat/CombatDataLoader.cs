using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using UnityEngine;

namespace Game.Data.Combat
{
    public static class CombatDataLoader
    {
        private const string DefaultResource = "CardCircus/CombatBalance";

        /// <summary>카드 카탈로그(기본 카드 포함 103장) 리소스. 상점 카드 표(ShopSimulation.json의 catalogResource)와 같은 파일이다.</summary>
        public const string CardCatalogResource = "CardCircus/CardSet1";

        public static CombatData LoadDefault()
        {
            var asset = Resources.Load<TextAsset>(DefaultResource);
            if (asset == null)
                throw new InvalidOperationException($"Combat balance resource '{DefaultResource}' was not found.");

            return Load(asset);
        }

        /// <summary>전투 수치 asset과 카드 카탈로그 리소스(<see cref="CardCatalogResource"/>)로 전투 데이터를 만든다.</summary>
        public static CombatData Load(TextAsset asset) => Load(asset, CardCatalogLoader.LoadCards(CardCatalogResource));

        /// <summary>전투 수치 asset과 이미 읽은 카드 카탈로그로 전투 데이터를 만든다(시작 덱 id는 카탈로그에 있어야 한다).</summary>
        public static CombatData Load(TextAsset asset, IReadOnlyList<CardDefinition> cards)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));
            if (cards == null)
                throw new ArgumentNullException(nameof(cards));

            var data = JsonUtility.FromJson<BalanceData>(asset.text);
            if (data?.combatRules == null || data.enemies == null || data.generalBattleOrder == null)
                throw new ArgumentException($"Combat balance asset '{asset.name}' is incomplete.", nameof(asset));

            var rules = data.combatRules;
            var setup = data.battleSetup;
            var rewards = data.bossRewards;
            return new CombatData(
                new CombatRules(rules.startingHealth, rules.minimumLeverageTenths, rules.maximumLeverageTenths,
                    rules.leverageStepTenths, rules.overkillReward, rules.bossFaceBonus, rules.leverageRewardPercent),
                new EnemyCatalog(data.enemies.Select(ToEnemy), data.generalBattleOrder.Select(ParseTier)),
                cards,
                setup == null ? null : new BattleSetup(setup.startingDeck ?? Array.Empty<string>(), setup.openingHandCount),
                rewards == null ? null : new BossRewardSettings(rewards.rerollStacks, rewards.innovationChoices));
        }

        private static EnemyDefinition ToEnemy(EnemyData enemy)
        {
            var phase = enemy.bossPhase;
            // JsonUtility can materialize an omitted nested object with all fields set to zero.
            var hasPhase = phase != null &&
                (phase.healthThresholdPercent != 0 || phase.cardsPerAction != 0 || phase.attackDiceCount != 0);
            var tier = ParseTier(enemy.tier);
            int order = enemy.order > 0 ? enemy.order : enemy.chapter;
            // 보스 행: 팩 = 보스 번호. pack만 적으면 bossOf로, bossOf만 적으면 pack으로 본다.
            int bossOf = tier == EnemyTier.Boss ? (enemy.bossOf > 0 ? enemy.bossOf : enemy.pack) : enemy.bossOf;
            string id = enemy.id;
            string nameId = enemy.nameId;
            if (enemy.pack > 0 || (tier == EnemyTier.Boss && bossOf > 0))
            {
                // 새 풀 행(ENEMY_DECK_1 4-1): 행 id와 이름 키를 pack·order·tier에서 만든다. 적어 두었으면 그 값이 먼저다.
                string tierName = tier.ToString().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(id))
                    id = tier == EnemyTier.Boss ? $"boss-{bossOf}-order-{order}" : $"pack-{enemy.pack}-order-{order}-{tierName}";
                if (string.IsNullOrWhiteSpace(nameId))
                    nameId = tier == EnemyTier.Boss ? $"chapter-{bossOf}-boss" : $"chapter-{order}-{tierName}";
            }
            return new EnemyDefinition(id, order, tier, enemy.manpower,
                enemy.cardsPerAction, enemy.attackDiceCount, enemy.attackFaces, enemy.artKey,
                hasPhase ? new BossPhase(phase.healthThresholdPercent, phase.cardsPerAction, phase.attackDiceCount) : null,
                bossOf, nameId, ToDeck(id, enemy.enemyDeck), enemy.pack);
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
            public string[] startingDeck;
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
            public int leverageRewardPercent = 100; // 비우면 보상도 배율 그대로
        }

        [Serializable]
        private sealed class EnemyData
        {
            public string id;       // 새 풀 행(pack > 0)은 비우면 pack-{pack}-order-{order}-{tier}, 보스는 boss-{보스}-order-{order}
            public int chapter;     // 진입 순서(T85). 새 풀 행은 order로 적어도 된다
            public int pack;        // 팩(테마) 1~3. 0이면 팩을 가리지 않는 옛 행. 보스 행은 bossOf와 같다
            public int order;       // 진입 순서 1~3. 0이면 chapter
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
