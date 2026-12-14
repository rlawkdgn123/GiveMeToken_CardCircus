using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Dice;
using Game.Core.Shop;

namespace Game.App.Simulation
{
    public sealed class SimulationRun
    {
        internal SimulationRun(int seed, SimulationMode mode, InvestmentStrategy strategy,
            IReadOnlyList<SixSidedDie> startingDice, IReadOnlyList<SixSidedDie> finalDice,
            IEnumerable<SimulationVisit> visits, decimal? finalHealth)
        {
            Seed = seed;
            Mode = mode;
            Strategy = strategy;
            StartingDice = Array.AsReadOnly(startingDice.ToArray());
            FinalDice = finalDice;
            Visits = Array.AsReadOnly(visits.ToArray());
            FinalHealth = finalHealth;
        }

        public int Seed { get; }
        public SimulationMode Mode { get; }
        public InvestmentStrategy Strategy { get; }
        public IReadOnlyList<SixSidedDie> StartingDice { get; }
        public IReadOnlyList<SixSidedDie> FinalDice { get; }
        public IReadOnlyList<SimulationVisit> Visits { get; }
        public decimal? FinalHealth { get; }
        public double TotalExpectedValue => FinalDice.Sum(die => (double)die.Total / die.Faces.Count);
        public IReadOnlyList<DieDistribution> DescribeFinalDice() =>
            Array.AsReadOnly(FinalDice.Select(die => new DieDistribution(die)).ToArray());
    }

    public sealed class DieDistribution
    {
        internal DieDistribution(SixSidedDie die)
        {
            Minimum = die.Faces[0];
            Maximum = die.Faces[die.Faces.Count - 1];
            Total = die.Total;
            Mean = (double)Total / die.Faces.Count;
            Variance = die.Faces.Average(face => Math.Pow((double)face - Mean, 2));
            var repeated = die.Faces.GroupBy(face => face).Where(group => group.Count() > 1).ToArray();
            RepeatedFaces = repeated.Sum(group => group.Count());
            RepeatedValues = repeated.Length;
            SingleOccurrenceFaces = die.Faces.Count - RepeatedFaces;
            EvenFaces = die.Faces.Count(face => face.IsEven);
            OddFaces = die.Faces.Count - EvenFaces;
            ZeroFaces = die.Faces.Count(face => face.IsZero);
            OneFaces = die.Faces.Count(face => face.IsOne);
            MultiplesOfThree = die.Faces.Count(face => face % 3 == 0);
        }

        public BigInteger Minimum { get; }
        public BigInteger Maximum { get; }
        public BigInteger Total { get; }
        public double Mean { get; }
        public double Variance { get; }
        public double StandardDeviation => Math.Sqrt(Variance);
        public int RepeatedFaces { get; }
        public int RepeatedValues { get; }
        public int SingleOccurrenceFaces { get; }
        public int EvenFaces { get; }
        public int OddFaces { get; }
        public int ZeroFaces { get; }
        public int OneFaces { get; }
        public int MultiplesOfThree { get; }
    }

    public sealed class SimulationVisit
    {
        internal SimulationVisit(int number, BigInteger budget, BigInteger spent, decimal? healthBeforeShopping,
            decimal? endingHealth, IEnumerable<SimulationAction> actions, IReadOnlyList<SixSidedDie> endingDice)
        {
            Number = number;
            Budget = budget;
            Spent = spent;
            HealthBeforeShopping = healthBeforeShopping;
            EndingHealth = endingHealth;
            Actions = Array.AsReadOnly(actions.ToArray());
            EndingDice = endingDice;
        }

        public int Number { get; }
        public BigInteger Budget { get; }
        public BigInteger Spent { get; }
        public decimal? HealthBeforeShopping { get; }
        public decimal? EndingHealth { get; }
        public IReadOnlyList<SimulationAction> Actions { get; }
        public IReadOnlyList<SixSidedDie> EndingDice { get; }
    }

    public enum SimulationActionKind { Display, Purchase, Reroll }

    public sealed class SimulationAction
    {
        private SimulationAction(SimulationActionKind kind, BigInteger cost, IReadOnlyList<DisplayedProduct> offers,
            IReadOnlyList<DisplayedCard> cards, ShopPurchaseResult purchase)
        {
            Kind = kind;
            Cost = cost;
            Offers = offers;
            Cards = cards;
            PurchaseResult = purchase;
        }

        public SimulationActionKind Kind { get; }
        public BigInteger Cost { get; }
        public IReadOnlyList<DisplayedProduct> Offers { get; }
        public IReadOnlyList<DisplayedCard> Cards { get; }
        public ShopPurchaseResult PurchaseResult { get; }

        internal static SimulationAction Display(ShopState shop, BigInteger cost = default)
        {
            return new SimulationAction(cost == 0 ? SimulationActionKind.Display : SimulationActionKind.Reroll,
                cost, Array.AsReadOnly(shop.Offers.Select(offer => new DisplayedProduct(offer)).ToArray()),
                Array.AsReadOnly(shop.CardOffers.Select(offer => new DisplayedCard(offer)).ToArray()), null);
        }

        internal static SimulationAction Purchase(ShopPurchaseResult result)
        {
            return new SimulationAction(SimulationActionKind.Purchase, result.Cost, Array.Empty<DisplayedProduct>(),
                Array.Empty<DisplayedCard>(), result);
        }
    }

    public sealed class DisplayedCard
    {
        internal DisplayedCard(ShopCardOffer offer)
        {
            SlotIndex = offer.SlotIndex;
            CardId = offer.Product?.Card.Id;
            Cost = offer.Cost;
        }

        public int SlotIndex { get; }
        public string CardId { get; }
        public int? Cost { get; }
    }

    public sealed class DisplayedProduct
    {
        internal DisplayedProduct(ShopOffer offer)
        {
            SlotIndex = offer.SlotIndex;
            ProductId = offer.Product.Id;
            AssignedTargetIndex = offer.AssignedTargetIndex;
        }

        public int SlotIndex { get; }
        public int ProductId { get; }
        public int? AssignedTargetIndex { get; }
    }
}
