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

        public EnemyDefinition(string id, int chapter, EnemyTier tier, int manpower, int cardsPerAction,
            int attackDiceCount, IEnumerable<int> attackFaces, string artKey = null, BossPhase bossPhase = null,
            int bossOf = 0, string nameId = null, EnemyDeckSpec deck = null)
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
        private readonly Dictionary<(int Chapter, EnemyTier Tier), EnemyDefinition> enemies =
            new Dictionary<(int Chapter, EnemyTier Tier), EnemyDefinition>();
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
                    : enemies.TryAdd((enemy.Chapter, enemy.Tier), enemy));
                if (!added)
                    throw new ArgumentException("Enemy rows must each have a unique ID and chapter/tier (boss: boss/order).", nameof(definitions));
                all.Add(enemy);
                chapters.Add(enemy.Chapter);
            }

            if (chapters.Count == 0)
                throw new ArgumentException("At least one chapter is required.", nameof(definitions));

            foreach (int chapter in chapters)
            {
                foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
                {
                    bool present = tier == EnemyTier.Boss
                        ? bosses.ContainsKey((chapter, chapter))
                        : enemies.ContainsKey((chapter, tier));
                    if (!present)
                        throw new ArgumentException($"Chapter {chapter} is missing its {tier} enemy row.", nameof(definitions));
                }
            }
        }

        /// <summary>
        /// 진입 순서 chapter 행의 적. 보스면 자기 챕터 번호 순서로 나온 보스(보스 n의 n번째 행)를 준다.
        /// 순서 자유에서 실제 보스는 <see cref="GetBoss"/>로 찾는다.
        /// </summary>
        public EnemyDefinition Get(int chapter, EnemyTier tier)
        {
            if (tier == EnemyTier.Boss)
                return GetBoss(chapter, chapter);
            if (!enemies.TryGetValue((chapter, tier), out var enemy))
                throw new ArgumentOutOfRangeException(nameof(chapter), $"No {tier} enemy for chapter {chapter}.");

            return enemy;
        }

        /// <summary>보스 boss(어느 챕터의 보스)가 진입 순서 order에서 나올 때의 행(T86, 9행 상수).</summary>
        public EnemyDefinition GetBoss(int boss, int order)
        {
            if (!bosses.TryGetValue((boss, order), out var enemy))
                throw new ArgumentOutOfRangeException(nameof(order), $"No row for boss {boss} entered as chapter {order}.");

            return enemy;
        }

        /// <summary>보스 boss의 행이 진입 순서 order에 있는가.</summary>
        public bool HasBoss(int boss, int order) => bosses.ContainsKey((boss, order));

        public EnemyDefinition GetForGeneralBattle(int chapter, int completedGeneralBattles)
        {
            if (completedGeneralBattles < 0 || completedGeneralBattles >= generalBattleOrder.Length)
                throw new ArgumentOutOfRangeException(nameof(completedGeneralBattles));

            return Get(chapter, generalBattleOrder[completedGeneralBattles]);
        }
    }
}
