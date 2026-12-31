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
        private readonly Dictionary<string, CardDefinition> enemyOnly;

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
            BossRewardSettings bossRewards, IEnumerable<CardDefinition> enemyOnlyCards = null)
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
            enemyOnly = enemyOnlyCards?.ToDictionary(card => card.Id, StringComparer.Ordinal);
            if (enemyOnly != null && enemyOnly.Keys.Any(cardsById.ContainsKey))
                throw new ArgumentException("Enemy-only IDs must not be in the player catalog.", nameof(enemyOnlyCards));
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

        public CardDefinition FindEnemyCard(string id) =>
            id != null && enemyOnly != null && enemyOnly.TryGetValue(id, out var card) ? card : FindCard(id);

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

        /// <summary>
        /// 덱(시작 덱·카드 제거 최소 덱)의 하한 = 시작 손패 + 1 (T120·D-002, 총괄 토론 15-4). 카드를 낼 때마다 낸 카드를 뺀 나머지에서
        /// 손패를 새로 뽑으므로 시작 손패 장수를 늘 채우려면 낸 카드 1장 몫이 더 필요하다. 시작 덱 검사(이 생성자)와
        /// 카드 제거 최소 덱 검사(SimulationDataLoader)가 이 함수 하나를 같이 쓴다. BattleState 생성자의 커스텀·테스트 덱 검사는 별개다.
        /// </summary>
        public static long MinimumDeckSize(int openingHandCount) => checked((long)openingHandCount + 1);

        /// <summary>
        /// 덱이 하한(시작 손패 + 1)에 못 미치는가: deckSize ≤ 시작 손패. 더하기 없이 비교하므로 openingHandCount가 int.MaxValue여도 넘치지 않는다(C-014).
        /// 시작 덱 검사와 카드 제거 최소 덱 검사가 이 비교를 같이 쓴다. 표시 숫자(손패 + 1)는 <see cref="MinimumDeckSize"/>가 long으로 계산한다.
        /// </summary>
        public static bool IsDeckTooSmall(int deckSize, int openingHandCount) => deckSize <= openingHandCount;

        public BattleSetup(IEnumerable<string> startingDeck, int openingHandCount)
        {
            var ids = (startingDeck ?? throw new ArgumentNullException(nameof(startingDeck))).ToArray();
            if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("The starting deck lists at least one card ID.", nameof(startingDeck));
            if (openingHandCount <= 0 || IsDeckTooSmall(ids.Length, openingHandCount))
                throw new ArgumentOutOfRangeException(nameof(openingHandCount),
                    $"The starting deck ({ids.Length}) needs at least the opening hand + 1 ({MinimumDeckSize(openingHandCount)}) cards.");

            StartingDeck = Array.AsReadOnly(ids);
            OpeningHandCount = openingHandCount;
        }
    }
}
