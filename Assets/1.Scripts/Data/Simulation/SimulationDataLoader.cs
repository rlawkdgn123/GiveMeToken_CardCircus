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
                    data.phases.Select(phase => phase.commonWeights), LoadCards(data.cards), LoadCardRemoval(data.cardRemoval));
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

        /// <summary>카드 제거 칸(T76). 행이 없으면(JsonUtility는 0으로 채운다) 카드 제거 없음. 최소 덱은 시작 손패 + 1 이상이어야 한다(낸 카드 1장 몫).</summary>
        private static CardRemovalSettings LoadCardRemoval(CardRemovalRow row)
        {
            if (row == null || (row.basePrice == 0 && row.priceStep == 0 && row.minimumDeckSize == 0))
                return null;

            var setup = CombatDataLoader.LoadDefault().BattleSetup;
            // 하한 = 시작 손패 + 1: 손패 4장을 늘 채우려면 낸 카드 1장 몫이 더 필요하다(BattleSetup.MinimumDeckSize, 시작 덱 검사와 같은 함수).
            if (setup != null && BattleSetup.IsDeckTooSmall(row.minimumDeckSize, setup.OpeningHandCount))
                throw new InvalidDataException($"Card removal minimum deck size {row.minimumDeckSize} is below the opening hand + 1 ({BattleSetup.MinimumDeckSize(setup.OpeningHandCount)}): refilling the hand of {setup.OpeningHandCount} needs one more card for the card played.");
            return new CardRemovalSettings(row.basePrice, row.priceStep, row.minimumDeckSize);
        }

        private static ShopCardSettings LoadCards(CardRow row)
        {
            if (row == null)
                return null;
            // T105: 카드는 모델(주사위·효과)을 가진 카탈로그(CardSet1.json)에서만 읽는다. 인라인 상품 목록(id·비용만)은 더는 카드를 만들 수 없다.
            if (row.products != null && row.products.Length != 0)
                throw new InvalidDataException("Inline card products are no longer supported; use a card catalog resource.");
            if (string.IsNullOrWhiteSpace(row.catalogResource))
                throw new InvalidDataException("The card row requires a card catalog resource.");

            var catalog = CardCatalogLoader.LoadCards(row.catalogResource);
            // 가중치가 둘 다 0이면 옛 동작대로 가중치 없는 생성(등급 구분 없이 고르게 뽑음, normalWeight null)으로 넘긴다(P-002).
            int? normalWeight = row.normalWeight == 0 && row.strongWeight == 0 ? (int?)null : row.normalWeight;
            return ShopCardSettings.FromCatalog(row.slotCount, row.normalPrice, row.strongPrice, catalog,
                normalWeight, row.strongWeight);
        }

        [Serializable]
        private sealed class Configuration
        {
            public int phaseSize;
            public int fixedTargetSlots;
            public int choiceTargetSlots;
            public int rerollPriceStep;
            public CardRow cards;
            public CardRemovalRow cardRemoval;
            public int dieChoiceSurcharge;
            public int faceChoiceSurcharge;
            public int[] rarityWeights;
            public Tier[] tiers;
            public Phase[] phases;
            public StartingSet[] startingSets;
            public IncomeProfile[] incomeProfiles;
        }

        [Serializable]
        private sealed class CardRemovalRow
        {
            public int basePrice;
            public int priceStep;
            public int minimumDeckSize;
        }

        [Serializable]
        private sealed class CardRow
        {
            public int slotCount;
            public int normalPrice;
            public int strongPrice;
            public int normalWeight;
            public int strongWeight;
            public string catalogResource;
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
