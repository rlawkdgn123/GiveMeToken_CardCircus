using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Events;
using Game.Core.Shop;
using Game.Core.Simulation;
using Game.Data.Combat;

namespace BalanceTuner.Data
{
    /// <summary>
    /// 게임 데이터 JSON 4개(CombatBalance·CardSet1·ShopSimulation·EventBalance)를 Unity 없이 읽는다.
    /// Unity 쪽 로더(CombatDataLoader·SimulationDataLoader·CardCatalogLoader·EventDataLoader)와 같은 결과를 만들도록
    /// 필드 의미와 검증을 그대로 옮겼다(JsonUtility → System.Text.Json). 읽기만 하고 쓰지 않는다.
    /// </summary>
    public static class ToolDataLoader
    {
        private const string CombatResource = "CardCircus/CombatBalance";
        /// <summary>코어 CombatDataLoader.CardCatalogResource와 같은 값(그 파일은 Unity 의존이라 링크하지 않는다).</summary>
        private const string CardCatalogResource = "CardCircus/CardSet1";
        private const string ShopResource = "CardCircus/ShopSimulation";
        private const string EventResource = "CardCircus/EventBalance";

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static ToolDataSet LoadDefault(string projectRoot = null)
        {
            projectRoot ??= ProjectPaths.FindRoot();
            string balance = Path.Combine(projectRoot, "Assets", "3.Resources", "Balance");
            string combatPath = ResourceFile(balance, CombatResource);
            string catalogPath = ResourceFile(balance, CardCatalogResource);
            string shopPath = ResourceFile(balance, ShopResource);
            string eventPath = ResourceFile(balance, EventResource);

            var cards = ReadCatalog(File.ReadAllText(catalogPath), CardCatalogResource);
            var combat = LoadCombat(File.ReadAllText(combatPath), combatPath, cards);
            var shop = LoadShop(File.ReadAllText(shopPath), shopPath, balance, combat);
            var events = LoadEvents(File.ReadAllText(eventPath), eventPath);
            return new ToolDataSet(projectRoot, combat, shop, events,
                new[] { combatPath, catalogPath, shopPath, eventPath }.Select(path => ProjectPaths.Relative(projectRoot, path)).ToArray());
        }

        /// <summary>코어 CardCatalogLoader.LoadCards와 같다: 리소스 텍스트를 Unity 무관한 CardJsonReader.ReadCatalog로 읽는다.</summary>
        private static IReadOnlyList<CardDefinition> ReadCatalog(string json, string resourcePath) =>
            CardJsonReader.ReadCatalog(json, $"Card catalog '{resourcePath}'");

        /// <summary>Resources.Load 경로("CardCircus/CardSet1")를 Balance 아래 모든 Resources 폴더에서 찾는다.</summary>
        private static string ResourceFile(string balanceRoot, string resourcePath)
        {
            var matches = Directory.EnumerateFiles(balanceRoot, Path.GetFileName(resourcePath) + ".json", SearchOption.AllDirectories)
                .Where(path => path.Replace('\\', '/').EndsWith("/Resources/" + resourcePath + ".json", StringComparison.Ordinal))
                .ToArray();
            if (matches.Length != 1)
                throw new FileNotFoundException($"Balance resource '{resourcePath}' was found {matches.Length} times under '{balanceRoot}'.");
            return matches[0];
        }

        // ───────────── 전투(CombatDataLoader) ─────────────

        /// <summary>코어 CombatDataLoader.Load(asset, cards)와 같다: 전투 수치 + 이미 읽은 카드 카탈로그(기본 카드 포함).</summary>
        public static CombatData LoadCombat(string json, string name, IReadOnlyList<CardDefinition> cards)
        {
            if (cards == null)
                throw new ArgumentNullException(nameof(cards));
            var data = JsonSerializer.Deserialize<CombatJson>(json, Options);
            if (data?.combatRules == null || data.enemies == null || data.generalBattleOrder == null)
                throw new ArgumentException($"Combat balance asset '{name}' is incomplete.");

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

        private static EnemyDefinition ToEnemy(EnemyJson enemy)
        {
            var phase = enemy.bossPhase;
            bool hasPhase = phase != null &&
                (phase.healthThresholdPercent != 0 || phase.cardsPerAction != 0 || phase.attackDiceCount != 0);
            // 코어 CombatDataLoader.ToEnemy와 같은 규칙(N40-LIVE): pack 0 = 팩을 가리지 않는 옛 행.
            var tier = ParseTier(enemy.tier);
            int order = enemy.order > 0 ? enemy.order : enemy.chapter;
            int bossOf = tier == EnemyTier.Boss ? (enemy.bossOf > 0 ? enemy.bossOf : enemy.pack) : enemy.bossOf;
            string id = enemy.id;
            string nameId = enemy.nameId;
            if (enemy.pack > 0 || (tier == EnemyTier.Boss && bossOf > 0))
            {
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

        /// <summary>적 덱 행(다섯 축 독립 필드) → EnemyDeckSpec. 데이터 JSON의 enemyDeck과 입력 파일의 enemyDeck이 같은 형식이다.</summary>
        public static EnemyDeckSpec ToDeck(string enemyId, EnemyDeckJson deck)
        {
            if (deck?.cards == null || deck.cards.Length == 0)
                return null;
            try
            {
                var chains = (deck.chains ?? Array.Empty<ChainJson>()).Select(chain => new EnemyChain(chain.from, chain.to));
                var phaseRefill = string.IsNullOrEmpty(deck.phaseRefill)
                    ? null
                    : EnemyRefillPattern.Create(ParseEnum<EnemyRefillShape>(deck.phaseRefill), deck.phaseCounts ?? Array.Empty<int>());
                return new EnemyDeckSpec(
                    (deck.dice ?? Array.Empty<DieJson>()).Select(die => (IEnumerable<int>)(die?.faces ?? Array.Empty<int>())),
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

        public static EnemyTier ParseTier(string tier)
        {
            if (!Enum.TryParse(tier, out EnemyTier parsed) || !Enum.IsDefined(typeof(EnemyTier), parsed))
                throw new ArgumentException($"Unknown enemy tier '{tier}'.");
            return parsed;
        }

        // ───────────── 상점 시뮬레이션(SimulationDataLoader + CardCatalogLoader) ─────────────

        public static ToolShopData LoadShop(string json, string name, string balanceRoot, CombatData combat)
        {
            try
            {
                var data = JsonSerializer.Deserialize<ShopJson>(json, Options);
                if (data?.tiers == null || data.rarityWeights == null || data.phases == null ||
                    data.startingSets == null || data.incomeProfiles == null)
                    throw new InvalidDataException("Missing shop, starting-set or income configuration.");
                if (data.tiers.Length != Enum.GetValues(typeof(ShopTier)).Length ||
                    data.tiers.Any(tier => tier?.productIds == null) ||
                    data.phases.Any(phase => phase?.commonWeights == null ||
                                             phase.independentBudgets?.Length != data.phaseSize) ||
                    data.startingSets.Any(set => string.IsNullOrWhiteSpace(set?.id) || set.faces == null) ||
                    data.incomeProfiles.Any(profile => string.IsNullOrWhiteSpace(profile?.id) || profile.netIncome == null))
                    throw new InvalidDataException("Tier, phase, set and income profile entries must be complete.");

                var cards = LoadCards(data.cards, balanceRoot);
                var shop = new ShopSettings(data.phaseSize, data.fixedTargetSlots, data.choiceTargetSlots,
                    data.rerollPriceStep, data.dieChoiceSurcharge, data.faceChoiceSurcharge,
                    data.tiers.SelectMany((tier, index) => tier.productIds.Select(id => new ShopProduct(id, (ShopTier)index))),
                    data.tiers.Select(tier => tier.price).ToArray(), data.rarityWeights,
                    data.phases.Select(phase => (IReadOnlyList<int>)phase.commonWeights), cards,
                    LoadCardRemoval(data.cardRemoval, combat));
                var settings = new SimulationSettings(shop,
                    data.phases.SelectMany(phase => phase.independentBudgets),
                    data.phases.Select(phase => phase.reserveHealth));
                var startingSets = data.startingSets.ToDictionary(
                    set => set.id, set => new SixSidedDie(set.faces), StringComparer.Ordinal);
                var profiles = data.incomeProfiles.ToDictionary(
                    profile => profile.id,
                    profile => profile.netIncome.Select(value => decimal.Parse(value, CultureInfo.InvariantCulture)).ToArray(),
                    StringComparer.Ordinal);
                if (profiles.Values.Any(income => income.Length != shop.VisitCount))
                    throw new InvalidDataException("Each visit must have a projected income for every profile.");

                return new ToolShopData(settings, startingSets, profiles);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidDataException ||
                                              exception is FormatException || exception is OverflowException)
            {
                throw new InvalidDataException($"Invalid shop simulation data in '{name}'.", exception);
            }
        }

        /// <summary>카드 제거 칸(T76). 코어 SimulationDataLoader.LoadCardRemoval과 같은 식·문구: 비교는 BattleSetup.IsDeckTooSmall(덱 장수 ≤ 시작 손패), 표시 숫자는 long BattleSetup.MinimumDeckSize(시작 손패 + 1).</summary>
        private static CardRemovalSettings LoadCardRemoval(CardRemovalJson row, CombatData combat)
        {
            if (row == null || (row.basePrice == 0 && row.priceStep == 0 && row.minimumDeckSize == 0))
                return null;

            var setup = combat.BattleSetup;
            if (setup != null && BattleSetup.IsDeckTooSmall(row.minimumDeckSize, setup.OpeningHandCount))
                throw new InvalidDataException($"Card removal minimum deck size {row.minimumDeckSize} is below the opening hand + 1 ({BattleSetup.MinimumDeckSize(setup.OpeningHandCount)}): refilling the hand of {setup.OpeningHandCount} needs one more card for the card played.");
            return new CardRemovalSettings(row.basePrice, row.priceStep, row.minimumDeckSize);
        }

        /// <summary>코어 SimulationDataLoader.LoadCards와 같다: 카드는 카탈로그에서만(인라인 상품 거부), 0/0 가중치는 normalWeight null(옛 동작).</summary>
        private static ShopCardSettings LoadCards(CardRowJson row, string balanceRoot)
        {
            if (row == null)
                return null;
            if (row.products != null && row.products.Length != 0)
                throw new InvalidDataException("Inline card products are no longer supported; use a card catalog resource.");
            if (string.IsNullOrWhiteSpace(row.catalogResource))
                throw new InvalidDataException("The card row requires a card catalog resource.");

            string catalogPath = ResourceFile(balanceRoot, row.catalogResource);
            var catalog = ReadCatalog(File.ReadAllText(catalogPath), row.catalogResource);
            int? normalWeight = row.normalWeight == 0 && row.strongWeight == 0 ? (int?)null : row.normalWeight;
            return ShopCardSettings.FromCatalog(row.slotCount, row.normalPrice, row.strongPrice, catalog,
                normalWeight, row.strongWeight);
        }

        // ───────────── 이벤트(EventDataLoader) ─────────────

        public static EventCatalog LoadEvents(string json, string name)
        {
            var data = JsonSerializer.Deserialize<EventsJson>(json, Options);
            if (data?.events == null || data.chapters == null || data.chapters.Any(chapter => chapter == null) ||
                data.events.Any(entry => entry?.options == null || entry.options.Any(option => option?.goals == null)))
                throw new ArgumentException($"Event balance asset '{name}' is incomplete.");

            return new EventCatalog(data.events.Select(entry => new EventDefinition(entry.id, entry.options.Select(ToOption))),
                data.chapters.Select(chapter => new EventChapterBalance(chapter.chapter, chapter.looseCardLimit,
                    chapter.tightCardLimit, chapter.looseDamageLimit, chapter.tightDamageLimit, chapter.smallHealthReward,
                    chapter.largeHealthReward, chapter.tradeCost)), data.eventsPerChapter, data.leverageTenths,
                data.rewardChoiceCount);
        }

        private static EventOption ToOption(EventOptionJson data)
        {
            if (!Enum.TryParse(data.kind, out EventOptionKind kind) || !Enum.IsDefined(typeof(EventOptionKind), kind))
                throw new ArgumentException($"Unknown event option kind '{data.kind}'.");
            return new EventOption(kind, data.goals, data.reward);
        }

        // ───────────── JSON 모양 ─────────────

#pragma warning disable CS0649
        private sealed class CombatJson
        {
            public CombatRulesJson combatRules;
            public string[] generalBattleOrder;
            public EnemyJson[] enemies;
            public SetupJson battleSetup;
            public BossRewardsJson bossRewards;
        }

        private sealed class SetupJson { public string[] startingDeck; public int openingHandCount; }
        private sealed class BossRewardsJson { public int rerollStacks; public int innovationChoices; }

        private sealed class CombatRulesJson
        {
            public int startingHealth;
            public int minimumLeverageTenths;
            public int maximumLeverageTenths;
            public int leverageStepTenths;
            public int overkillReward;
            public int bossFaceBonus;
            public int leverageRewardPercent = 100; // 비우면 보상도 배율 그대로
        }

        private sealed class EnemyJson
        {
            public string id;
            public int chapter;
            public int pack;
            public int order;
            public string tier;
            public int manpower;
            public int cardsPerAction;
            public int attackDiceCount;
            public int[] attackFaces;
            public string artKey;
            public BossPhaseJson bossPhase;
            public int bossOf;
            public string nameId;
            public EnemyDeckJson enemyDeck;
        }

        private sealed class BossPhaseJson { public int healthThresholdPercent; public int cardsPerAction; public int attackDiceCount; }

        private sealed class ShopJson
        {
            public int phaseSize;
            public int fixedTargetSlots;
            public int choiceTargetSlots;
            public int rerollPriceStep;
            public CardRowJson cards;
            public CardRemovalJson cardRemoval;
            public int dieChoiceSurcharge;
            public int faceChoiceSurcharge;
            public int[] rarityWeights;
            public TierJson[] tiers;
            public PhaseJson[] phases;
            public StartingSetJson[] startingSets;
            public IncomeProfileJson[] incomeProfiles;
        }

        private sealed class CardRemovalJson { public int basePrice; public int priceStep; public int minimumDeckSize; }

        private sealed class CardRowJson
        {
            public int slotCount;
            public int normalPrice;
            public int strongPrice;
            public int normalWeight;
            public int strongWeight;
            public string catalogResource;
            public CardProductJson[] products;
        }

        private sealed class CardProductJson { public string id; public string tier; public int playCost; public string artKey; }
        private sealed class TierJson { public int price; public int[] productIds; }
        private sealed class PhaseJson { public int[] commonWeights; public int[] independentBudgets; public int reserveHealth; }
        private sealed class StartingSetJson { public string id; public int[] faces; }
        private sealed class IncomeProfileJson { public string id; public string[] netIncome; }

        private sealed class EventsJson
        {
            public int eventsPerChapter;
            public int leverageTenths;
            public int rewardChoiceCount;
            public EventChapterJson[] chapters;
            public EventDefinitionJson[] events;
        }

        private sealed class EventChapterJson
        {
            public int chapter;
            public int looseCardLimit;
            public int tightCardLimit;
            public int looseDamageLimit;
            public int tightDamageLimit;
            public int smallHealthReward;
            public int largeHealthReward;
            public int tradeCost;
        }

        private sealed class EventDefinitionJson { public string id; public EventOptionJson[] options; }
        private sealed class EventOptionJson { public string kind; public string[] goals; public string reward; }
#pragma warning restore CS0649
    }

    /// <summary>적 덱 행 JSON(다섯 축 독립 필드). 데이터 JSON의 enemyDeck과 입력 파일이 같은 모양이다.</summary>
    public sealed class EnemyDeckJson
    {
        public DieJson[] dice;
        public string[] cards;
        public string order;
        public ChainJson[] chains;
        public string refill;
        public int[] counts;
        public int[] plays;
        public int phasePlayBonus;
        public string phaseRefill;
        public int[] phaseCounts;
    }

    public sealed class DieJson { public int[] faces; }
    public sealed class ChainJson { public string from; public string to; }

    public sealed class ToolShopData
    {
        private readonly Dictionary<string, SixSidedDie> startingSets;
        private readonly Dictionary<string, decimal[]> incomeProfiles;

        internal ToolShopData(SimulationSettings settings, Dictionary<string, SixSidedDie> startingSets,
            Dictionary<string, decimal[]> incomeProfiles)
        {
            Settings = settings;
            this.startingSets = startingSets;
            this.incomeProfiles = incomeProfiles;
        }

        public SimulationSettings Settings { get; }
        public int StartingSetCount => startingSets.Count;
        public int IncomeProfileCount => incomeProfiles.Count;

        /// <summary>SimulationData.StartingDice와 같다: 한 세트를 주사위 수(코어 상수)만큼 복사.</summary>
        public IReadOnlyList<SixSidedDie> StartingDice(string setId) =>
            Array.AsReadOnly(Enumerable.Repeat(startingSets[setId], CardEvaluator.DiceCount).ToArray());
    }

    public sealed class ToolDataSet
    {
        public ToolDataSet(string projectRoot, CombatData combat, ToolShopData shop, EventCatalog events, string[] sourceFiles)
        {
            ProjectRoot = projectRoot;
            Combat = combat;
            Shop = shop;
            Events = events;
            SourceFiles = sourceFiles;
        }

        public string ProjectRoot { get; }
        public CombatData Combat { get; }
        public ToolShopData Shop { get; }
        public EventCatalog Events { get; }
        public string[] SourceFiles { get; }

        /// <summary>카드 id → 카탈로그 카드(기본 카드 포함, 없으면 null). 적 덱 카드·후보 검증이 쓴다.</summary>
        public Func<string, CardDefinition> CardLookup => Combat.FindCard;
    }

    public static class ProjectPaths
    {
        /// <summary>현재 폴더나 실행 파일 위치에서 올라가며 Assets 폴더와 HARNESS.md가 있는 저장소 루트를 찾는다.</summary>
        public static string FindRoot()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) && File.Exists(Path.Combine(dir.FullName, "HARNESS.md")))
                        return dir.FullName;
                }
            }
            throw new DirectoryNotFoundException("Could not find the repository root (Assets + HARNESS.md).");
        }

        public static string Relative(string root, string path) =>
            Path.GetRelativePath(root, path).Replace('\\', '/');
    }
}
