using System;
using System.Collections.Generic;
using System.Numerics;

namespace Game.Core.Combat
{
    public enum EnemyTier
    {
        Easy,
        Medium,
        Hard,
        Elite,
        Boss
    }

    public sealed class BossPhase
    {
        public int HealthThresholdPercent { get; }
        public int CardsPerAction { get; }
        public int AttackDiceCount { get; }

        public BossPhase(int healthThresholdPercent, int cardsPerAction, int attackDiceCount)
        {
            if (healthThresholdPercent <= 0 || healthThresholdPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(healthThresholdPercent));
            if (cardsPerAction <= 0)
                throw new ArgumentOutOfRangeException(nameof(cardsPerAction));
            if (attackDiceCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(attackDiceCount));

            HealthThresholdPercent = healthThresholdPercent;
            CardsPerAction = cardsPerAction;
            AttackDiceCount = attackDiceCount;
        }
    }

    public sealed class EnemyDefinition
    {
        private const int FacesPerDie = 6;

        public string Id { get; }

        /// <summary>
        /// 몇 번째로 들어간 챕터의 행인가(T85 진입 순서, 1~3). 기존 「chapter-n」 행 = n번째 챕터.
        /// </summary>
        public int Chapter { get; }
        public EnemyTier Tier { get; }
        public int Manpower { get; }
        public int CardsPerAction { get; }
        public int AttackDiceCount { get; }
        public IReadOnlyList<int> AttackFaces { get; }
        public string ArtKey { get; }
        public BossPhase BossPhase { get; }

        /// <summary>
        /// 보스 행이면 어느 챕터의 보스인가(보스 정체, 1~3). 보스는 「보스 × 진입 순서」 9행이다(T86).
        /// 보스가 아니면 0.
        /// </summary>
        public int BossOf { get; }

        /// <summary>
        /// 이름·설명 문자열 키에 쓰는 id(enemy.{NameId}.name). 보스 9행은 같은 보스끼리 하나의 키를 쓴다.
        /// 따로 적지 않으면 Id.
        /// </summary>
        public string NameId { get; }

        /// <summary>
        /// 적 카드 덱 행(N40 다섯 축). 있으면 적 턴을 덱 카드 처리로 한다(전투 연결 전까지는 데이터·보고서용).
        /// 없으면 기존 공격 주사위 행.
        /// </summary>
        public EnemyDeckSpec Deck { get; }

        /// <summary>
        /// 어느 팩(테마 1~3)의 행인가(N40-LIVE). 일반·엘리트 행은 (팩, 진입 순서, 등급)마다 한 행이고, 보스 행은 보스 번호 = 팩 번호다.
        /// 0이면 「팩을 가리지 않는 행」(팩 구분이 없던 옛 행·테스트용): 모든 팩이 같은 행을 쓴다.
        /// </summary>
        public int Pack { get; }

        public EnemyDefinition(string id, int chapter, EnemyTier tier, int manpower, int cardsPerAction,
            int attackDiceCount, IEnumerable<int> attackFaces, string artKey = null, BossPhase bossPhase = null,
            int bossOf = 0, string nameId = null, EnemyDeckSpec deck = null, int pack = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("An enemy ID is required.", nameof(id));
            if (chapter <= 0)
                throw new ArgumentOutOfRangeException(nameof(chapter));
            if (!Enum.IsDefined(typeof(EnemyTier), tier))
                throw new ArgumentOutOfRangeException(nameof(tier));
            if (manpower <= 0)
                throw new ArgumentOutOfRangeException(nameof(manpower));
            if (cardsPerAction <= 0)
                throw new ArgumentOutOfRangeException(nameof(cardsPerAction));
            if (attackDiceCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(attackDiceCount));
            if (bossPhase != null && tier != EnemyTier.Boss)
                throw new ArgumentException("Only a boss can have a second combat phase.", nameof(bossPhase));
            if (bossOf < 0 || (bossOf != 0 && tier != EnemyTier.Boss))
                throw new ArgumentOutOfRangeException(nameof(bossOf), "Only a boss row names the chapter boss it is.");
            if (pack < 0)
                throw new ArgumentOutOfRangeException(nameof(pack));
            if (tier == EnemyTier.Boss && pack != 0 && pack != (bossOf == 0 ? chapter : bossOf))
                throw new ArgumentException("A boss row's pack is its boss number.", nameof(pack));

            var faces = new List<int>(attackFaces ?? throw new ArgumentNullException(nameof(attackFaces)));
            if (faces.Count != FacesPerDie || faces.Exists(face => face < 0))
                throw new ArgumentException("Each attack die must have six nonnegative faces.", nameof(attackFaces));

            Id = id;
            Chapter = chapter;
            Tier = tier;
            Manpower = manpower;
            CardsPerAction = cardsPerAction;
            AttackDiceCount = attackDiceCount;
            AttackFaces = faces.AsReadOnly();
            ArtKey = artKey;
            BossPhase = bossPhase;
            BossOf = tier == EnemyTier.Boss ? (bossOf == 0 ? chapter : bossOf) : 0;
            NameId = string.IsNullOrWhiteSpace(nameId) ? id : nameId;
            Deck = deck;
            Pack = tier == EnemyTier.Boss ? BossOf : pack;
        }

        public bool IsActionDueAfterCard(int totalCardsPlayed)
        {
            if (totalCardsPlayed < 0)
                throw new ArgumentOutOfRangeException(nameof(totalCardsPlayed));

            return totalCardsPlayed > 0 && totalCardsPlayed % CardsPerAction == 0;
        }

        public BigInteger RollAttack(Random random)
        {
            return RollAttack(random, AttackDiceCount, out _);
        }

        internal BigInteger RollAttack(Random random, int diceCount, out IReadOnlyList<BigInteger> rolls)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var faces = new BigInteger[diceCount];
            BigInteger total = BigInteger.Zero;
            for (int index = 0; index < diceCount; index++)
            {
                faces[index] = AttackFaces[random.Next(AttackFaces.Count)];
                total += faces[index];
            }

            rolls = Array.AsReadOnly(faces);
            return total;
        }
    }

    public sealed class EnemyCatalog
    {
        // 일반·엘리트 행 열쇠 = (팩, 진입 순서, 등급). 팩 0은 팩을 가리지 않는 행(옛 행·테스트용).
        private readonly Dictionary<(int Pack, int Order, EnemyTier Tier), EnemyDefinition> enemies =
            new Dictionary<(int Pack, int Order, EnemyTier Tier), EnemyDefinition>();
        private readonly Dictionary<(int Boss, int Order), EnemyDefinition> bosses =
            new Dictionary<(int Boss, int Order), EnemyDefinition>();
        private readonly List<EnemyDefinition> all = new List<EnemyDefinition>();
        private readonly EnemyTier[] generalBattleOrder;

        public IReadOnlyCollection<EnemyDefinition> All => all.AsReadOnly();
        public int GeneralBattlesPerChapter => generalBattleOrder.Length;

        public EnemyCatalog(IEnumerable<EnemyDefinition> definitions, IEnumerable<EnemyTier> generalBattleOrder)
        {
            if (definitions == null)
                throw new ArgumentNullException(nameof(definitions));

            this.generalBattleOrder = new List<EnemyTier>(
                generalBattleOrder ?? throw new ArgumentNullException(nameof(generalBattleOrder))).ToArray();
            if (this.generalBattleOrder.Length == 0 ||
                Array.Exists(this.generalBattleOrder, tier => tier != EnemyTier.Easy &&
                    tier != EnemyTier.Medium && tier != EnemyTier.Hard))
                throw new ArgumentException("The general battle order must contain general enemy tiers.", nameof(generalBattleOrder));

            var chapters = new HashSet<int>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var enemy in definitions)
            {
                bool added = enemy != null && ids.Add(enemy.Id) && (enemy.Tier == EnemyTier.Boss
                    ? bosses.TryAdd((enemy.BossOf, enemy.Chapter), enemy)
                    : enemies.TryAdd((enemy.Pack, enemy.Chapter, enemy.Tier), enemy));
                if (!added)
                    throw new ArgumentException("Enemy rows must each have a unique ID and pack/order/tier (boss: boss/order).", nameof(definitions));
                all.Add(enemy);
                chapters.Add(enemy.Chapter);
            }

            if (chapters.Count == 0)
                throw new ArgumentException("At least one chapter is required.", nameof(definitions));

            // 진입 순서마다 보스(자기 번호) 하나, 그리고 이 카탈로그의 모든 팩이 일반·엘리트 네 등급을 다 가져야 한다.
            var packs = new HashSet<int>();
            foreach (var key in enemies.Keys)
                packs.Add(key.Pack);
            foreach (int order in chapters)
            {
                if (!bosses.ContainsKey((order, order)))
                    throw new ArgumentException($"Chapter {order} is missing its {EnemyTier.Boss} enemy row.", nameof(definitions));
                foreach (int pack in packs)
                foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
                {
                    if (tier != EnemyTier.Boss && !enemies.ContainsKey((pack, order, tier)))
                        throw new ArgumentException($"Pack {pack} order {order} is missing its {tier} enemy row.", nameof(definitions));
                }
            }
            if (packs.Count == 0)
                throw new ArgumentException("At least one general or elite enemy row is required.", nameof(definitions));
        }

        /// <summary>
        /// 팩을 가리지 않는 행(<see cref="EnemyDefinition.Pack"/> 0)으로 진입 순서 order의 적을 찾는다(팩 구분이 없던 옛 행·테스트용).
        /// 팩 행이 있는 카탈로그는 팩이 필요하니 <see cref="Get(int, int, EnemyTier)"/>를 쓴다. 보스면 자기 번호 순서로 나온 보스(보스 n의 n번째 행)를 준다.
        /// </summary>
        public EnemyDefinition Get(int order, EnemyTier tier)
        {
            if (tier == EnemyTier.Boss)
                return GetBoss(order, order);
            if (!enemies.TryGetValue((0, order, tier), out var enemy))
                throw new ArgumentOutOfRangeException(nameof(order), $"No pack-less {tier} enemy for entry order {order}; ask with a pack.");

            return enemy;
        }

        /// <summary>
        /// 팩 pack을 진입 순서 order에서 만났을 때의 일반·엘리트 적(N40-LIVE: 45행 = 팩 3 × 순서 3 × 등급 5 중 보스 아닌 36행).
        /// 팩 전용 행이 없으면 팩을 가리지 않는 행을 쓴다. 보스면 그 팩의 보스 × 순서 행(<see cref="GetBoss"/>).
        /// </summary>
        public EnemyDefinition Get(int pack, int order, EnemyTier tier)
        {
            if (tier == EnemyTier.Boss)
                return GetBoss(pack, order);
            if (!enemies.TryGetValue((pack, order, tier), out var enemy) && !enemies.TryGetValue((0, order, tier), out enemy))
                throw new ArgumentOutOfRangeException(nameof(order), $"No {tier} enemy for pack {pack} entry order {order}.");

            return enemy;
        }

        /// <summary>팩 pack의 진입 순서 order 엘리트.</summary>
        public EnemyDefinition GetElite(int pack, int order) => Get(pack, order, EnemyTier.Elite);

        /// <summary>이벤트 전투의 적 = 그 팩·진입 순서의 중간(Medium) 행(T42).</summary>
        public EnemyDefinition GetEventBattle(int pack, int order) => Get(pack, order, EnemyTier.Medium);

        /// <summary>보스 boss(어느 챕터의 보스)가 진입 순서 order에서 나올 때의 행(T86, 9행 상수).</summary>
        public EnemyDefinition GetBoss(int boss, int order)
        {
            if (!bosses.TryGetValue((boss, order), out var enemy))
                throw new ArgumentOutOfRangeException(nameof(order), $"No row for boss {boss} entered as chapter {order}.");

            return enemy;
        }

        /// <summary>보스 boss의 행이 진입 순서 order에 있는가.</summary>
        public bool HasBoss(int boss, int order) => bosses.ContainsKey((boss, order));

        /// <summary>팩을 가리지 않는 행으로 진입 순서 order의 일반 전투 적(옛 행·테스트용). 팩 행은 <see cref="GetForGeneralBattle(int, int, int)"/>.</summary>
        public EnemyDefinition GetForGeneralBattle(int order, int completedGeneralBattles)
        {
            if (completedGeneralBattles < 0 || completedGeneralBattles >= generalBattleOrder.Length)
                throw new ArgumentOutOfRangeException(nameof(completedGeneralBattles));

            return Get(order, generalBattleOrder[completedGeneralBattles]);
        }

        /// <summary>팩 pack의 진입 순서 order에서 일반 전투를 completedGeneralBattles번 끝낸 뒤 만나는 적(일반 전투 순서 Easy·Easy·Medium·Medium·Hard).</summary>
        public EnemyDefinition GetForGeneralBattle(int pack, int order, int completedGeneralBattles)
        {
            if (completedGeneralBattles < 0 || completedGeneralBattles >= generalBattleOrder.Length)
                throw new ArgumentOutOfRangeException(nameof(completedGeneralBattles));

            return Get(pack, order, generalBattleOrder[completedGeneralBattles]);
        }
    }
}
