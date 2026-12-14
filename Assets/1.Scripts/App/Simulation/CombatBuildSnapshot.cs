using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;

namespace Game.App.Simulation
{
    public enum CombatBuildArchetype
    {
        BasicOnly,
        Equal,
        Focused
    }

    public sealed class CombatBuildSnapshot
    {
        public CombatBuildArchetype Archetype { get; }
        public int Seed { get; }
        public int Visits { get; }
        public IReadOnlyList<SixSidedDie> Dice { get; }
        public IReadOnlyList<CardDefinition> Deck { get; }
        public BigInteger CardSpend { get; }
        public BigInteger ModificationSpend { get; }
        public BigInteger RerollSpend { get; }

        public CombatBuildSnapshot(CombatBuildArchetype archetype, int seed, int visits,
            IReadOnlyList<SixSidedDie> dice, IReadOnlyList<CardDefinition> deck)
            : this(archetype, seed, visits, dice, deck, BigInteger.Zero, BigInteger.Zero, BigInteger.Zero)
        {
        }

        internal CombatBuildSnapshot(CombatBuildArchetype archetype, int seed, int visits,
            IReadOnlyList<SixSidedDie> dice, IReadOnlyList<CardDefinition> deck,
            BigInteger cardSpend, BigInteger modificationSpend, BigInteger rerollSpend)
        {
            if (!Enum.IsDefined(typeof(CombatBuildArchetype), archetype))
                throw new ArgumentOutOfRangeException(nameof(archetype));
            if (visits < 0)
                throw new ArgumentOutOfRangeException(nameof(visits));
            if (dice == null || dice.Count != CardEvaluator.DiceCount || dice.Any(die => die == null))
                throw new ArgumentException("The build needs four dice in fixed order.", nameof(dice));
            if (deck == null || deck.Count == 0 || deck.Any(card => card == null))
                throw new ArgumentException("The build needs a nonempty deck.", nameof(deck));

            Archetype = archetype;
            Seed = seed;
            Visits = visits;
            Dice = Array.AsReadOnly(dice.ToArray());
            Deck = Array.AsReadOnly(deck.ToArray());
            CardSpend = cardSpend;
            ModificationSpend = modificationSpend;
            RerollSpend = rerollSpend;
        }
    }
}
