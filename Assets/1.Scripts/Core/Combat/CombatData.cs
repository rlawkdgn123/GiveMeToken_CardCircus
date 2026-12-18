using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core.Combat
{
    /// <summary>
    /// 전투 데이터 묶음(T105): 규칙, 적 카탈로그, 카드 카탈로그(기본 카드 포함 103장), 시작 덱·시작 손패(<see cref="BattleSetup"/>), 보스 보상.
    /// 옛 「기본 카드 하나(BaseCard)」 개념은 없다. 기본 카드는 <see cref="CardDefinition.IsBasic"/>인 카탈로그 카드(10000·10100)다.
    /// </summary>
    public sealed class CombatData
    {
        private readonly Dictionary<string, CardDefinition> cardsById;

        public CombatRules Rules { get; }
        public EnemyCatalog Enemies { get; }

        /// <summary>카드 카탈로그 전체(기본 카드 포함, 데이터 순서).</summary>
        public IReadOnlyList<CardDefinition> Cards { get; }

        public BattleSetup BattleSetup { get; }
        public BossRewardSettings BossRewards { get; }

        public CombatData(CombatRules rules, EnemyCatalog enemies, IEnumerable<CardDefinition> cards)
            : this(rules, enemies, cards, null)
        {
        }

        public CombatData(CombatRules rules, EnemyCatalog enemies, IEnumerable<CardDefinition> cards, BattleSetup battleSetup)
            : this(rules, enemies, cards, battleSetup, null)
        {
        }

        public CombatData(CombatRules rules, EnemyCatalog enemies, IEnumerable<CardDefinition> cards, BattleSetup battleSetup,
            BossRewardSettings bossRewards)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            var list = (cards ?? throw new ArgumentNullException(nameof(cards))).ToArray();
            if (list.Length == 0 || list.Any(card => card == null))
                throw new ArgumentException("The card catalog needs at least one card and no missing card.", nameof(cards));
            if (list.Select(card => card.Id).Distinct(StringComparer.Ordinal).Count() != list.Length)
                throw new ArgumentException("Card IDs must be unique in the catalog.", nameof(cards));

            Cards = Array.AsReadOnly(list);
            cardsById = list.ToDictionary(card => card.Id, StringComparer.Ordinal);
            BattleSetup = battleSetup;
            BossRewards = bossRewards;
            if (battleSetup != null)
            {
                foreach (string id in battleSetup.StartingDeck)
                {
                    if (!cardsById.ContainsKey(id))
                        throw new ArgumentException($"The starting deck card '{id}' is not in the card catalog.", nameof(battleSetup));
                }
            }
        }

        /// <summary>id로 카드를 찾는다. 없으면 null.</summary>
        public CardDefinition FindCard(string id) =>
            id != null && cardsById.TryGetValue(id, out var card) ? card : null;

        /// <summary>id로 카드를 찾는다. 없으면 예외.</summary>
        public CardDefinition GetCard(string id) =>
            FindCard(id) ?? throw new ArgumentException($"Card '{id}' is not in the card catalog.", nameof(id));

        /// <summary>시작 덱(데이터의 카드 id 순서 그대로, 같은 카드 객체를 장수만큼).</summary>
        public IEnumerable<CardDefinition> CreateStartingDeck()
        {
            var setup = BattleSetup ?? throw new InvalidOperationException("Battle setup data is missing.");
            return setup.StartingDeck.Select(GetCard).ToArray();
        }
    }

    public sealed class BossRewardSettings
    {
        public int RerollStacks { get; }
        public int InnovationChoices { get; }

        public BossRewardSettings(int rerollStacks, int innovationChoices)
        {
            if (rerollStacks < 0)
                throw new ArgumentOutOfRangeException(nameof(rerollStacks));
            if (innovationChoices < 0)
                throw new ArgumentOutOfRangeException(nameof(innovationChoices));

            RerollStacks = rerollStacks;
            InnovationChoices = innovationChoices;
        }
    }

    /// <summary>전투 시작 설정(T104·T105): 시작 덱 = 카드 id 배열(장수는 배열 길이), 시작 손패 장수.</summary>
    public sealed class BattleSetup
    {
        /// <summary>시작 덱 카드 id(데이터 순서).</summary>
        public IReadOnlyList<string> StartingDeck { get; }

        public int StartingDeckCount => StartingDeck.Count;
        public int OpeningHandCount { get; }

        public BattleSetup(IEnumerable<string> startingDeck, int openingHandCount)
        {
            var ids = (startingDeck ?? throw new ArgumentNullException(nameof(startingDeck))).ToArray();
            if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("The starting deck lists at least one card ID.", nameof(startingDeck));
            if (openingHandCount <= 0 || openingHandCount > ids.Length)
                throw new ArgumentOutOfRangeException(nameof(openingHandCount));

            StartingDeck = Array.AsReadOnly(ids);
            OpeningHandCount = openingHandCount;
        }
    }
}
