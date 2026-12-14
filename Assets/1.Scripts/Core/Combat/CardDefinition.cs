using System;
using System.Collections.Generic;

namespace Game.Core.Combat
{
    public sealed class CardDefinition
    {
        public string Id { get; }
        public int Cost { get; }
        public string ArtKey { get; }
        public IReadOnlyList<CardEffectDefinition> Effects { get; }

        public CardDefinition(string id, int cost, string artKey = null, IEnumerable<CardEffectDefinition> effects = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A card ID is required.", nameof(id));
            if (cost < 0)
                throw new ArgumentOutOfRangeException(nameof(cost));

            Id = id;
            Cost = cost;
            ArtKey = artKey;
            Effects = effects == null
                ? Array.Empty<CardEffectDefinition>()
                : new List<CardEffectDefinition>(effects).AsReadOnly();
        }
    }

    public sealed class CardEffectDefinition
    {
        public IReadOnlyList<CardRuleDefinition> Conditions { get; }
        public IReadOnlyList<CardRuleDefinition> Results { get; }

        public CardEffectDefinition(IEnumerable<CardRuleDefinition> conditions, IEnumerable<CardRuleDefinition> results)
        {
            Conditions = new List<CardRuleDefinition>(
                conditions ?? throw new ArgumentNullException(nameof(conditions))).AsReadOnly();
            Results = new List<CardRuleDefinition>(
                results ?? throw new ArgumentNullException(nameof(results))).AsReadOnly();
        }
    }

    public sealed class CardRuleDefinition
    {
        public string Type { get; }
        public string ParametersJson { get; }

        public CardRuleDefinition(string type, string parametersJson = null)
        {
            if (string.IsNullOrWhiteSpace(type))
                throw new ArgumentException("A card rule type is required.", nameof(type));

            Type = type;
            ParametersJson = parametersJson;
        }
    }
}
