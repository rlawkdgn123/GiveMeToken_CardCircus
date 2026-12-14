using System;

namespace Game.Core.Combat
{
    public sealed class CombatData
    {
        public CombatRules Rules { get; }
        public EnemyCatalog Enemies { get; }
        public CardDefinition BaseCard { get; }

        public CombatData(CombatRules rules, EnemyCatalog enemies, CardDefinition baseCard)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            BaseCard = baseCard ?? throw new ArgumentNullException(nameof(baseCard));
        }
    }
}
