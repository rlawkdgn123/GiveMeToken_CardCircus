using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Shop;
using UnityEngine;

namespace Game.Data.Combat
{
    internal static class CardCatalogLoader
    {
        internal static IReadOnlyList<ShopCardProduct> Load(string resourcePath, string baseCardId)
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
                throw new InvalidDataException($"Card catalog resource '{resourcePath}' was not found.");

            var document = JsonUtility.FromJson<Catalog>(asset.text);
            if (document?.cards == null || document.cards.Any(card => card == null))
                throw new InvalidDataException($"Card catalog '{asset.name}' requires a card list.");

            return Array.AsReadOnly(document.cards.Select(card => ReadCard(card, baseCardId)).ToArray());
        }

        private static ShopCardProduct ReadCard(Card entry, string baseCardId)
        {
            if (entry.rules == null || entry.rules.Any(rule => rule == null) || entry.damage?.dice == null ||
                string.IsNullOrWhiteSpace(entry.name))
                throw new InvalidDataException($"Incomplete definition for card '{entry.id}'.");

            ShopCardTier tier = entry.tier switch
            {
                "normal" => ShopCardTier.Normal,
                "strong" => ShopCardTier.Strong,
                _ => throw new InvalidDataException($"Unknown tier '{entry.tier}' for card '{entry.id}'.")
            };
            var damage = ReadDamage(entry);
            var rules = entry.rules.Select(rule => new CardDiceRule(rule.src, rule.cond, rule.n,
                ReadTarget(rule.target), rule.op, rule.value));
            var card = new CardDefinition(entry.id, entry.cost, entry.artKey, effects: null, diceRules: rules,
                damage: damage, name: entry.name);
            return new ShopCardProduct(card, tier, string.Equals(card.Id, baseCardId, StringComparison.Ordinal));
        }

        private static CardDiceTarget ReadTarget(string value)
        {
            if (value == "self")
                return CardDiceTarget.Self;
            if (value == "after_all")
                return CardDiceTarget.AllFollowing;
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int die))
                return CardDiceTarget.Die(die);
            throw new InvalidDataException($"Unknown rule target '{value}'.");
        }

        private static CardDamageDefinition ReadDamage(Card card)
        {
            string[] parts = (card.damage.factor ?? string.Empty).Split('.');
            if (parts.Length > 2 || parts.Any(string.IsNullOrEmpty) ||
                !BigInteger.TryParse(string.Concat(parts), NumberStyles.None, CultureInfo.InvariantCulture, out var numerator))
                throw new InvalidDataException($"Invalid damage factor for card '{card.id}'.");

            var denominator = parts.Length == 1 ? BigInteger.One : BigInteger.Pow(10, parts[1].Length);
            return new CardDamageDefinition(card.damage.dice, numerator, denominator);
        }

#pragma warning disable CS0649 // JsonUtility populates these fields.
        [Serializable]
        private sealed class Catalog
        {
            public Card[] cards;
        }

        [Serializable]
        private sealed class Card
        {
            public string id;
            public string name;
            public string tier;
            public int cost;
            public string artKey;
            public Rule[] rules;
            public Damage damage;
        }

        [Serializable]
        private sealed class Rule
        {
            public int src;
            public string cond;
            public int n;
            public string target;
            public string op;
            public int value;
        }

        [Serializable]
        private sealed class Damage
        {
            public int[] dice;
            public string factor;
        }
#pragma warning restore CS0649
    }
}
