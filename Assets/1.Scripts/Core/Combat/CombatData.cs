using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core.Combat
{
    public sealed class CombatData
    {
        public CombatRules Rules { get; }
        public EnemyCatalog Enemies { get; }
        public CardDefinition BaseCard { get; }
        public BattleSetup BattleSetup { get; }
        public BossRewardSettings BossRewards { get; }

        public CombatData(CombatRules rules, EnemyCatalog enemies, CardDefinition baseCard)
            : this(rules, enemies, baseCard, null)
        {
        }

        public CombatData(CombatRules rules, EnemyCatalog enemies, CardDefinition baseCard, BattleSetup battleSetup)
            : this(rules, enemies, baseCard, battleSetup, null)
        {
        }

        public CombatData(CombatRules rules, EnemyCatalog enemies, CardDefinition baseCard, BattleSetup battleSetup,
            BossRewardSettings bossRewards)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            BaseCard = baseCard ?? throw new ArgumentNullException(nameof(baseCard));
            BattleSetup = battleSetup;
            BossRewards = bossRewards;
        }

        public IEnumerable<CardDefinition> CreateStartingDeck()
        {
            var setup = BattleSetup ?? throw new InvalidOperationException("Battle setup data is missing.");
            return Enumerable.Repeat(BaseCard, setup.StartingDeckCount);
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

    public sealed class BattleSetup
    {
        public int StartingDeckCount { get; }
        public int OpeningHandCount { get; }

        public BattleSetup(int startingDeckCount, int openingHandCount)
        {
            if (startingDeckCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(startingDeckCount));
            if (openingHandCount <= 0 || openingHandCount > startingDeckCount)
                throw new ArgumentOutOfRangeException(nameof(openingHandCount));

            StartingDeckCount = startingDeckCount;
            OpeningHandCount = openingHandCount;
        }
    }
}
