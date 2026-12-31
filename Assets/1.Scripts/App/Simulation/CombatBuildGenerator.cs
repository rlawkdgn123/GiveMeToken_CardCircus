using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Combat;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Core.Simulation;

namespace Game.App.Simulation
{
    // Isolates shop growth with mode A budgets so battle outcomes cannot alter cohort composition.
    public sealed class CombatBuildGenerator
    {
        private const int FocusDieIndex = 1;
        // 기획 T116 결정(임의 결정, 결정 로그 참조)으로 채택한 임시안: 옛 N7·S1 / N6·N1·N2·S3의 역할(모든 주사위를 고르게 쓰는 카드 / 2번 주사위를 키워 쓰는 카드)을
        // 새 카드 풀에서 가장 가까운 카드로 옮긴 임시 목록이다. 기획이 정하면 이 두 줄만 바꾼다.
        private static readonly string[] EqualCardOrder = { "30001", "40003" };
        private static readonly string[] FocusedCardOrder = { "20204", "20205", "20203", "20007" };

        private readonly SimulationSettings settings;
        private readonly CombatData combat;

        public CombatBuildGenerator(SimulationSettings settings, CombatData combat)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.combat = combat ?? throw new ArgumentNullException(nameof(combat));
        }

        public IReadOnlyList<CombatBuildSnapshot> Generate(CombatBuildArchetype archetype, int seed,
            IReadOnlyList<SixSidedDie> startingDice)
        {
            var cardOrder = CardOrder(archetype);
            var deck = combat.CreateStartingDeck().ToList();
            var ownedCardIds = new HashSet<string>(deck.Select(card => card.Id), StringComparer.Ordinal);
            var snapshots = new List<CombatBuildSnapshot>(settings.Shop.PhaseCount + 1)
            {
                new CombatBuildSnapshot(archetype, seed, 0, startingDice, deck)
            };
            var visitSeeds = new Random(seed);
            IReadOnlyList<SixSidedDie> dice = snapshots[0].Dice;
            BigInteger cardSpend = BigInteger.Zero;
            BigInteger modificationSpend = BigInteger.Zero;
            BigInteger rerollSpend = BigInteger.Zero;

            for (int visit = 1; visit <= settings.Shop.VisitCount; visit++)
            {
                // Reset both streams per visit so earlier purchase and reroll counts cannot shift later visits' seeds.
                var shop = new ShopState(settings.Shop, visit, dice, new Random(visitSeeds.Next()),
                    new Random(visitSeeds.Next()));
                var spent = ShopVisit(shop, settings.IndependentBudgets[visit - 1], archetype, cardOrder,
                    deck, ownedCardIds);
                dice = shop.Dice;
                cardSpend += spent.Card;
                modificationSpend += spent.Modification;
                rerollSpend += spent.Reroll;

                if (visit % settings.Shop.PhaseSize == 0)
                {
                    snapshots.Add(new CombatBuildSnapshot(archetype, seed, visit, dice, deck,
                        cardSpend, modificationSpend, rerollSpend));
                }
            }

            return snapshots.AsReadOnly();
        }

        public IReadOnlyList<CombatBuildSnapshot> GenerateCohort(int seed, int memberCount,
            IReadOnlyList<SixSidedDie> startingDice)
        {
            if (memberCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(memberCount));

            var cohort = new List<CombatBuildSnapshot>();
            var seeds = new Random(seed);
            for (int member = 0; member < memberCount; member++)
            {
                int memberSeed = seeds.Next();
                cohort.AddRange(Generate(CombatBuildArchetype.BasicOnly, memberSeed, startingDice));
                cohort.AddRange(Generate(CombatBuildArchetype.Equal, memberSeed, startingDice));
                cohort.AddRange(Generate(CombatBuildArchetype.Focused, memberSeed, startingDice));
            }

            return cohort.AsReadOnly();
        }

        private static (BigInteger Card, BigInteger Modification, BigInteger Reroll) ShopVisit(ShopState shop,
            BigInteger balance, CombatBuildArchetype archetype, IReadOnlyList<string> cardOrder,
            ICollection<CardDefinition> deck, ISet<string> ownedCardIds)
        {
            // One copy per card and one card per visit keep the archetype decks comparable.
            // This benchmark policy does not restrict purchases in the game.
            bool boughtCard = false;
            BigInteger cardSpend = BigInteger.Zero;
            BigInteger modificationSpend = BigInteger.Zero;
            BigInteger rerollSpend = BigInteger.Zero;
            while (true)
            {
                var card = boughtCard ? null : SelectCard(shop.CardOffers, balance, cardOrder, ownedCardIds);
                if (card != null)
                {
                    if (!shop.TryPurchaseCard(card, balance, out var purchase))
                        throw new InvalidOperationException("The chosen card purchase was rejected.");
                    deck.Add(purchase.Card);
                    ownedCardIds.Add(purchase.Card.Id);
                    balance = purchase.RemainingBalance;
                    cardSpend += purchase.Cost;
                    boughtCard = true;
                    continue;
                }

                var modification = SelectModification(shop, balance, archetype);
                if (modification != null)
                {
                    if (!shop.TryPurchase(modification, balance, out var purchase))
                        throw new InvalidOperationException("The chosen modification purchase was rejected.");
                    balance = purchase.RemainingBalance;
                    modificationSpend += purchase.Cost;
                    continue;
                }

                var rerollCost = shop.NextRerollCost;
                if (balance < rerollCost + shop.MinimumPurchaseCost || !shop.TryReroll(balance, out balance))
                    return (cardSpend, modificationSpend, rerollSpend);
                rerollSpend += rerollCost;
            }
        }

        private static IReadOnlyList<string> CardOrder(CombatBuildArchetype archetype)
        {
            switch (archetype)
            {
                case CombatBuildArchetype.BasicOnly: return Array.Empty<string>();
                case CombatBuildArchetype.Equal: return EqualCardOrder;
                case CombatBuildArchetype.Focused: return FocusedCardOrder;
                default: throw new ArgumentOutOfRangeException(nameof(archetype));
            }
        }

        private static ShopCardOffer SelectCard(IReadOnlyList<ShopCardOffer> offers, BigInteger balance,
            IReadOnlyList<string> cardOrder, ISet<string> ownedCardIds)
        {
            foreach (string id in cardOrder)
            {
                if (ownedCardIds.Contains(id))
                    continue;

                foreach (var offer in offers)
                {
                    if (offer.IsAvailable && offer.Product.Card.Id == id && offer.Cost.Value <= balance)
                        return offer;
                }
            }
            return null;
        }

        private static ShopPurchaseOption SelectModification(ShopState shop, BigInteger balance,
            CombatBuildArchetype archetype)
        {
            ShopPurchaseOption best = null;
            bool focused = archetype == CombatBuildArchetype.Focused;
            foreach (var option in shop.GetPurchaseOptions())
            {
                if (option.Cost > balance || option.ExpectedTotalChange <= 0 ||
                    (focused && option.TargetIndex != FocusDieIndex))
                    continue;

                if (best == null || IsBetter(option, best, shop.Dice, focused))
                    best = option;
            }
            return best;
        }

        private static bool IsBetter(ShopPurchaseOption option, ShopPurchaseOption best,
            IReadOnlyList<SixSidedDie> dice, bool focused)
        {
            if (!focused)
            {
                int comparison = dice[option.TargetIndex].Total.CompareTo(dice[best.TargetIndex].Total);
                if (comparison != 0)
                    return comparison < 0;
            }

            return option.ExpectedTotalChange * best.Cost > best.ExpectedTotalChange * option.Cost;
        }
    }
}
