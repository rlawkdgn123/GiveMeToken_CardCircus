using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Core.Simulation;
using Game.Data.Combat;
using UnityEngine;

namespace Game.Data.Simulation
{
    public sealed class SimulationData
    {
        private readonly Dictionary<string, SixSidedDie> startingSets;
        private readonly Dictionary<string, decimal[]> incomeProfiles;

        internal SimulationData(SimulationSettings settings, Dictionary<string, SixSidedDie> startingSets,
            Dictionary<string, decimal[]> incomeProfiles)
        {
            Settings = settings;
            this.startingSets = startingSets;
            this.incomeProfiles = incomeProfiles;
        }

        public SimulationSettings Settings { get; }

        public IReadOnlyList<SixSidedDie> StartingDice(string setId)
        {
            return Array.AsReadOnly(Enumerable.Repeat(startingSets[setId], 4).ToArray());
        }

        public decimal ProjectedIncome(string profileId, int visitNumber)
        {
            return incomeProfiles[profileId][visitNumber - 1];
        }
    }

    public static class SimulationDataLoader
    {
        public const string DefaultResourcePath = "CardCircus/ShopSimulation";

        public static SimulationData LoadDefault()
        {
            return Load(Resources.Load<TextAsset>(DefaultResourcePath));
        }

        public static SimulationData Load(TextAsset asset)
        {
            if (asset == null)
                throw new ArgumentException("A shop simulation data TextAsset is required.", nameof(asset));

            try
            {
                var data = JsonUtility.FromJson<Configuration>(asset.text);
                if (data?.tiers == null || data.rarityWeights == null || data.phases == null ||
                    data.startingSets == null || data.incomeProfiles == null)
                    throw new InvalidDataException("Missing shop, starting-set or income configuration.");
                if (data.tiers.Length != Enum.GetValues(typeof(ShopTier)).Length ||
                    data.tiers.Any(tier => tier?.productIds == null) ||
                    data.phases.Any(phase => phase?.commonWeights == null ||
                                             phase.independentBudgets?.Length != data.phaseSize) ||
                    data.startingSets.Any(set => string.IsNullOrWhiteSpace(set?.id) || set.faces == null) ||
                    data.incomeProfiles.Any(profile => string.IsNullOrWhiteSpace(profile?.id) || profile.netIncome == null))
                    throw new InvalidDataException("Tier, phase, set and income profile entries must be complete.");

                var shop = new ShopSettings(data.phaseSize, data.fixedTargetSlots, data.choiceTargetSlots,
                    data.rerollPriceStep, data.dieChoiceSurcharge, data.faceChoiceSurcharge,
                    data.tiers.SelectMany((tier, index) => tier.productIds.Select(id => new ShopProduct(id, (ShopTier)index))),
                    data.tiers.Select(tier => tier.price).ToArray(), data.rarityWeights,
                    data.phases.Select(phase => phase.commonWeights), LoadCards(data.cards));
                var settings = new SimulationSettings(shop,
                    data.phases.SelectMany(phase => phase.independentBudgets),
                    data.phases.Select(phase => phase.reserveHealth));
                var startingSets = data.startingSets.ToDictionary(
                    set => set.id, set => new SixSidedDie(set.faces), StringComparer.Ordinal);
                var profiles = data.incomeProfiles.ToDictionary(
                    profile => profile.id,
                    profile => profile.netIncome.Select(value => decimal.Parse(value, CultureInfo.InvariantCulture)).ToArray(),
                    StringComparer.Ordinal);
                if (profiles.Values.Any(income => income.Length != shop.VisitCount))
                    throw new InvalidDataException("Each visit must have a projected income for every profile.");

                return new SimulationData(settings, startingSets, profiles);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidDataException ||
                                              exception is FormatException ||
                                              exception is OverflowException)
            {
                throw new InvalidDataException($"Invalid shop simulation data in '{asset.name}'.", exception);
            }
        }

        private static ShopCardSettings LoadCards(CardRow row)
        {
            if (row == null)
                return null;
            if (row.products == null || row.products.Any(product => product == null))
                throw new InvalidDataException("The card row requires an explicit product list.");

            if (row.products.Length == 0)
                return new ShopCardSettings(row.slotCount, row.normalPrice, row.strongPrice, Array.Empty<ShopCardProduct>());

            string baseCardId = CombatDataLoader.LoadDefault().BaseCard.Id;
            var products = row.products.Select(product =>
            {
                if (!Enum.TryParse(product.tier, out ShopCardTier tier) || !Enum.IsDefined(typeof(ShopCardTier), tier))
                    throw new InvalidDataException($"Invalid shop tier for card '{product.id}'.");
                var card = new CardDefinition(product.id, product.playCost, product.artKey);
                return new ShopCardProduct(card, tier, string.Equals(card.Id, baseCardId, StringComparison.Ordinal));
            });
            return new ShopCardSettings(row.slotCount, row.normalPrice, row.strongPrice, products);
        }

        [Serializable]
        private sealed class Configuration
        {
            public int phaseSize;
            public int fixedTargetSlots;
            public int choiceTargetSlots;
            public int rerollPriceStep;
            public CardRow cards;
            public int dieChoiceSurcharge;
            public int faceChoiceSurcharge;
            public int[] rarityWeights;
            public Tier[] tiers;
            public Phase[] phases;
            public StartingSet[] startingSets;
            public IncomeProfile[] incomeProfiles;
        }

        [Serializable]
        private sealed class CardRow
        {
            public int slotCount;
            public int normalPrice;
            public int strongPrice;
            public CardProduct[] products;
        }

        [Serializable]
        private sealed class CardProduct
        {
            public string id;
            public string tier;
            public int playCost;
            public string artKey;
        }

        [Serializable]
        private sealed class Tier
        {
            public int price;
            public int[] productIds;
        }

        [Serializable]
        private sealed class Phase
        {
            public int[] commonWeights;
            public int[] independentBudgets;
            public int reserveHealth;
        }

        [Serializable]
        private sealed class StartingSet
        {
            public string id;
            public int[] faces;
        }

        [Serializable]
        private sealed class IncomeProfile
        {
            public string id;
            public string[] netIncome;
        }
    }
}
