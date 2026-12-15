using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Shop;
using UnityEngine;

namespace Game.Data.Combat
{
    /// <summary>상점 카드 카탈로그(CARD_SET_1 3절 형식) 읽기. 카드의 price는 상점 등급 가격과 같아야 한다.</summary>
    internal static class CardCatalogLoader
    {
        internal static IReadOnlyList<ShopCardProduct> Load(string resourcePath, string baseCardId, int normalPrice,
            int strongPrice)
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
                throw new InvalidDataException($"Card catalog resource '{resourcePath}' was not found.");

            string context = $"Card catalog '{asset.name}'";
            var root = CardJsonReader.ParseObject(asset.text, context);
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
    }
}
