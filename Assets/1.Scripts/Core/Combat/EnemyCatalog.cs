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
        public int Chapter { get; }
        public EnemyTier Tier { get; }
        public int Manpower { get; }
        public int CardsPerAction { get; }
        public int AttackDiceCount { get; }
        public IReadOnlyList<int> AttackFaces { get; }
        public string ArtKey { get; }
        public BossPhase BossPhase { get; }

        public EnemyDefinition(string id, int chapter, EnemyTier tier, int manpower, int cardsPerAction,
            int attackDiceCount, IEnumerable<int> attackFaces, string artKey = null, BossPhase bossPhase = null)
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
        private readonly EnemyTier[] generalBattleOrder;

        public IReadOnlyCollection<EnemyDefinition> All => enemies.Values;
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
                if (enemy == null || !ids.Add(enemy.Id) || !enemies.TryAdd((enemy.Chapter, enemy.Tier), enemy))
                    throw new ArgumentException("Enemy rows must each have a unique ID and chapter/tier.", nameof(definitions));
                chapters.Add(enemy.Chapter);
            }

            if (chapters.Count == 0)
                throw new ArgumentException("At least one chapter is required.", nameof(definitions));

            foreach (int chapter in chapters)
            {
                foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
                {
                    if (!enemies.ContainsKey((chapter, tier)))
                        throw new ArgumentException($"Chapter {chapter} is missing its {tier} enemy row.", nameof(definitions));
                }
            }
        }

        public EnemyDefinition Get(int chapter, EnemyTier tier)
        {
            if (!enemies.TryGetValue((chapter, tier), out var enemy))
                throw new ArgumentOutOfRangeException(nameof(chapter), $"No {tier} enemy for chapter {chapter}.");

            return enemy;
        }

        public EnemyDefinition GetForGeneralBattle(int chapter, int completedGeneralBattles)
        {
            if (completedGeneralBattles < 0 || completedGeneralBattles >= generalBattleOrder.Length)
                throw new ArgumentOutOfRangeException(nameof(completedGeneralBattles));

            return Get(chapter, generalBattleOrder[completedGeneralBattles]);
        }
    }
}
