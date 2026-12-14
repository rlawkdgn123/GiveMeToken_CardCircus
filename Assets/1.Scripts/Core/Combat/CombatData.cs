using System;

namespace Game.Core.Combat
{
    public sealed class CombatData
    {
        public CombatRules Rules { get; }
        public EnemyCatalog Enemies { get; }
        public CardDefinition BaseCard { get; }
        public BattleSetup BattleSetup { get; }

        public CombatData(CombatRules rules, EnemyCatalog enemies, CardDefinition baseCard)
            : this(rules, enemies, baseCard, null)
        {
        }

        public CombatData(CombatRules rules, EnemyCatalog enemies, CardDefinition baseCard, BattleSetup battleSetup)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            BaseCard = baseCard ?? throw new ArgumentNullException(nameof(baseCard));
            BattleSetup = battleSetup;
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
