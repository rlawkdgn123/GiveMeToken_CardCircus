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
            string shopPath = ResourceFile(balance, ShopResource);
            string eventPath = ResourceFile(balance, EventResource);

            var combat = LoadCombat(File.ReadAllText(combatPath), combatPath);
            var shop = LoadShop(File.ReadAllText(shopPath), shopPath, balance, combat);
            var events = LoadEvents(File.ReadAllText(eventPath), eventPath);
            return new ToolDataSet(projectRoot, combat, shop, events,
                new[] { combatPath, shop.CatalogPath, shopPath, eventPath }.Select(path => ProjectPaths.Relative(projectRoot, path)).ToArray());
        }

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

        public static CombatData LoadCombat(string json, string name)
        {
            var data = JsonSerializer.Deserialize<CombatJson>(json, Options);
            if (data?.combatRules == null || data.enemies == null || data.generalBattleOrder == null)
                throw new ArgumentException($"Combat balance asset '{name}' is incomplete.");

            var baseCard = ReadBaseCard(json, name);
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

        private static EnemyDefinition ToEnemy(EnemyJson enemy)
        {
            var phase = enemy.bossPhase;
            bool hasPhase = phase != null &&
                (phase.healthThresholdPercent != 0 || phase.cardsPerAction != 0 || phase.attackDiceCount != 0);
            return new EnemyDefinition(enemy.id, enemy.chapter, ParseTier(enemy.tier), enemy.manpower,
                enemy.cardsPerAction, enemy.attackDiceCount, enemy.attackFaces, enemy.artKey,
                hasPhase ? new BossPhase(phase.healthThresholdPercent, phase.cardsPerAction, phase.attackDiceCount) : null,
                enemy.bossOf, enemy.nameId, ToDeck(enemy.id, enemy.enemyDeck));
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

        private static CardDefinition ReadBaseCard(string json, string name)
        {
            string context = $"Combat balance '{name}' baseCard";
            var root = CardJsonReader.ParseObject(json, context);
            var card = CardJsonReader.ReadDefinition(CardJsonReader.GetObject(root, "baseCard", context), context);
            if (!card.HasEffect)
                throw new ArgumentException($"{context}: the base card needs at least one step.");
            return card;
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

                string catalogPath = null;
                var cards = LoadCards(data.cards, combat, balanceRoot, ref catalogPath);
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

                return new ToolShopData(settings, startingSets, profiles, catalogPath);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidDataException ||
                                              exception is FormatException || exception is OverflowException)
            {
                throw new InvalidDataException($"Invalid shop simulation data in '{name}'.", exception);
            }
        }

        private static CardRemovalSettings LoadCardRemoval(CardRemovalJson row, CombatData combat)
        {
            if (row == null || (row.basePrice == 0 && row.priceStep == 0 && row.minimumDeckSize == 0))
                return null;
            var setup = combat.BattleSetup;
            if (setup != null && row.minimumDeckSize < setup.OpeningHandCount)
                throw new InvalidDataException($"Card removal minimum deck size {row.minimumDeckSize} is below the opening hand {setup.OpeningHandCount}.");
            return new CardRemovalSettings(row.basePrice, row.priceStep, row.minimumDeckSize);
        }

        private static ShopCardSettings LoadCards(CardRowJson row, CombatData combat, string balanceRoot, ref string catalogPath)
        {
            if (row == null)
                return null;
            if (!string.IsNullOrWhiteSpace(row.catalogResource))
            {
                if (row.products != null && row.products.Length != 0)
                    throw new InvalidDataException("Use a card catalog resource or inline products in one card row.");
                catalogPath = ResourceFile(balanceRoot, row.catalogResource);
                var catalog = LoadCardCatalog(File.ReadAllText(catalogPath), Path.GetFileNameWithoutExtension(catalogPath),
                    combat.BaseCard.Id, row.normalPrice, row.strongPrice);
                return new ShopCardSettings(row.slotCount, row.normalPrice, row.strongPrice, catalog,
                    row.normalWeight, row.strongWeight);
            }

            if (row.products == null || row.products.Any(product => product == null))
                throw new InvalidDataException("The card row requires an explicit product list or catalog resource.");

            string inlineBaseCardId = row.products.Length == 0 ? null : combat.BaseCard.Id;
            var products = row.products.Select(product =>
            {
                if (!Enum.TryParse(product.tier, out ShopCardTier tier) || !Enum.IsDefined(typeof(ShopCardTier), tier))
                    throw new InvalidDataException($"Invalid shop tier for card '{product.id}'.");
                var card = new CardDefinition(product.id, product.playCost, product.artKey);
                return new ShopCardProduct(card, tier, string.Equals(card.Id, inlineBaseCardId, StringComparison.Ordinal));
            });
            return row.normalWeight == 0 && row.strongWeight == 0
                ? new ShopCardSettings(row.slotCount, row.normalPrice, row.strongPrice, products)
                : new ShopCardSettings(row.slotCount, row.normalPrice, row.strongPrice, products,
                    row.normalWeight, row.strongWeight);
        }

        /// <summary>상점 카드 카탈로그(CARD_SET_1 3절 형식). Unity의 CardCatalogLoader와 같은 검증.</summary>
        private static IReadOnlyList<ShopCardProduct> LoadCardCatalog(string json, string assetName, string baseCardId,
            int normalPrice, int strongPrice)
        {
            string context = $"Card catalog '{assetName}'";
            var root = CardJsonReader.ParseObject(json, context);
            var products = new List<ShopCardProduct>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in CardJsonReader.GetArray(root, "cards", context))
            {
                var entry = node as IReadOnlyDictionary<string, object>
                            ?? throw new InvalidDataException($"{context}: every card must be an object.");
                var card = CardJsonReader.ReadDefinition(entry, context);
                string cardContext = $"{context} card '{card.Id}'";
                if (!ids.Add(card.Id))
                    throw new InvalidDataException($"{cardContext}: duplicate card ID.");
                if (string.IsNullOrWhiteSpace(CardJsonReader.GetString(entry, "name", cardContext)))
                    throw new InvalidDataException($"{cardContext}: 'name' is required.");

                string tierText = CardJsonReader.GetString(entry, "tier", cardContext);
                ShopCardTier tier = tierText switch
                {
                    "normal" => ShopCardTier.Normal,
                    "strong" => ShopCardTier.Strong,
                    _ => throw new InvalidDataException($"{cardContext}: unknown tier '{tierText}'.")
                };
                int price = CardJsonReader.GetInt(entry, "price", cardContext);
                int tierPrice = tier == ShopCardTier.Normal ? normalPrice : strongPrice;
                if (price != tierPrice)
                    throw new InvalidDataException(
                        $"{cardContext}: price {price} does not match the {tierText} shop price {tierPrice}.");

                products.Add(new ShopCardProduct(card, tier, string.Equals(card.Id, baseCardId, StringComparison.Ordinal)));
            }

            if (products.Count == 0)
                throw new InvalidDataException($"{context}: the card list is empty.");
            return products.AsReadOnly();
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

        private sealed class SetupJson { public int startingDeckCount; public int openingHandCount; }
        private sealed class BossRewardsJson { public int rerollStacks; public int innovationChoices; }

        private sealed class CombatRulesJson
        {
            public int startingHealth;
            public int minimumLeverageTenths;
            public int maximumLeverageTenths;
            public int leverageStepTenths;
            public int overkillReward;
            public int bossFaceBonus;
        }

        private sealed class EnemyJson
        {
            public string id;
            public int chapter;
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
            Dictionary<string, decimal[]> incomeProfiles, string catalogPath)
        {
            Settings = settings;
            this.startingSets = startingSets;
            this.incomeProfiles = incomeProfiles;
            CatalogPath = catalogPath;
        }

        public SimulationSettings Settings { get; }
        public string CatalogPath { get; }
        public int StartingSetCount => startingSets.Count;
        public int IncomeProfileCount => incomeProfiles.Count;

        /// <summary>SimulationData.StartingDice와 같다: 한 세트를 4개 복사.</summary>
        public IReadOnlyList<SixSidedDie> StartingDice(string setId) =>
            Array.AsReadOnly(Enumerable.Repeat(startingSets[setId], 4).ToArray());

        /// <summary>적 덱 카드 id → 상점 카드 카탈로그의 카드(CombatBenchmarkMenu.CardLookup과 같다).</summary>
        public Func<string, CardDefinition> CardLookup =>
            id => Settings.Shop.Cards?.Products.FirstOrDefault(product => product.Card.Id == id)?.Card;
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
