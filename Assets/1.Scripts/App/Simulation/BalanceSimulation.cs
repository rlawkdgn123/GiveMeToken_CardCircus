using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Game.Core.Dice;
using Game.Core.Shop;
using Game.Core.Simulation;

namespace Game.App.Simulation
{
    public enum SimulationMode { IndependentBudgets, HealthFlow }
    public enum InvestmentStrategy { Equal, FocusOne, FocusTwo, Random }

    public sealed class BalanceSimulation
    {
        private readonly SimulationSettings settings;

        public BalanceSimulation(SimulationSettings settings)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public SimulationRun Run(SimulationMode mode, InvestmentStrategy strategy, int seed,
            IReadOnlyList<SixSidedDie> startingDice, int startingHealth,
            Func<int, IReadOnlyList<SixSidedDie>, decimal> projectedIncome = null)
        {
            if (!Enum.IsDefined(typeof(SimulationMode), mode))
                throw new ArgumentOutOfRangeException(nameof(mode));
            if (!Enum.IsDefined(typeof(InvestmentStrategy), strategy))
                throw new ArgumentOutOfRangeException(nameof(strategy));
            if (startingDice == null || startingDice.Count != 4 || startingDice.Any(die => die == null))
                throw new ArgumentException("A run requires four dice in fixed order.", nameof(startingDice));
            if (mode == SimulationMode.HealthFlow && (startingHealth <= 0 || projectedIncome == null))
                throw new ArgumentException("Health-flow mode requires positive starting health and a projected income per visit.");

            var seedSource = new Random(seed);
            var shopRandom = new Random(seedSource.Next());
            var strategyRandom = new Random(seedSource.Next());
            var cardRandom = new Random(seedSource.Next());
            var focus = ChooseFocus(strategy, startingDice.Count, strategyRandom);
            IReadOnlyList<SixSidedDie> dice = Array.AsReadOnly(startingDice.ToArray());
            decimal? health = mode == SimulationMode.HealthFlow ? startingHealth : (decimal?)null;
            var visits = new List<SimulationVisit>(settings.Shop.VisitCount);

            for (int number = 1; number <= settings.Shop.VisitCount; number++)
            {
                int phase = settings.Shop.GetPhaseIndex(number);
                decimal? healthBeforeShopping = null;
                BigInteger budget = settings.IndependentBudgets[number - 1];
                if (health.HasValue)
                {
                    healthBeforeShopping = Math.Max(0, health.Value + projectedIncome(number, dice));
                    if (healthBeforeShopping == 0)
                    {
                        health = 0;
                        break;
                    }

                    budget = new BigInteger(Math.Max(0, healthBeforeShopping.Value - settings.ReserveHealth[phase]));
                }

                var shop = new ShopState(settings.Shop, number, dice, shopRandom, cardRandom);
                var actions = new List<SimulationAction> { SimulationAction.Display(shop) };
                BigInteger balance = ShopUntilDone(shop, budget, strategy, focus, strategyRandom, actions);
                dice = Array.AsReadOnly(shop.Dice.ToArray());
                BigInteger spent = budget - balance;
                health = healthBeforeShopping.HasValue ? healthBeforeShopping.Value - (decimal)spent : (decimal?)null;
                visits.Add(new SimulationVisit(number, budget, spent, healthBeforeShopping, health, actions, dice));
            }

            return new SimulationRun(seed, mode, strategy, startingDice, dice, visits, health);
        }

        private static BigInteger ShopUntilDone(ShopState shop, BigInteger balance, InvestmentStrategy strategy,
            IReadOnlyList<int> focus, Random random, ICollection<SimulationAction> actions)
        {
            while (true)
            {
                var options = shop.GetPurchaseOptions().Where(option => option.Cost <= balance);
                if (focus.Count != 0)
                    options = options.Where(option => focus.Contains(option.TargetIndex));
                var ordered = options.Where(option => option.ExpectedTotalChange > 0).OrderBy(option => option.Offer.SlotIndex)
                    .ThenBy(option => option.TargetIndex).ThenBy(option => option.FaceIndex);
                var best = Select(ordered, shop.Dice, strategy, random);
                if (best != null)
                {
                    if (!shop.TryPurchase(best, balance, out var purchase))
                        throw new InvalidOperationException("A current, affordable shop option could not be purchased.");
                    balance = purchase.RemainingBalance;
                    actions.Add(SimulationAction.Purchase(purchase));
                    continue;
                }

                var rerollCost = shop.NextRerollCost;
                if (balance < rerollCost + shop.MinimumPurchaseCost ||
                    !shop.TryReroll(balance, out var remaining))
                    return balance;

                balance = remaining;
                actions.Add(SimulationAction.Display(shop, rerollCost));
            }
        }

        private static ShopPurchaseOption Select(IEnumerable<ShopPurchaseOption> options, IReadOnlyList<SixSidedDie> dice,
            InvestmentStrategy strategy, Random random)
        {
            if (strategy == InvestmentStrategy.Random)
            {
                var candidates = options.ToArray();
                return candidates.Length == 0 ? null : candidates[random.Next(candidates.Length)];
            }

            ShopPurchaseOption best = null;
            foreach (var option in options)
            {
                if (best == null || IsBetter(option, best, dice, strategy))
                    best = option;
            }
            return best;
        }

        private static bool IsBetter(ShopPurchaseOption option, ShopPurchaseOption best, IReadOnlyList<SixSidedDie> dice,
            InvestmentStrategy strategy)
        {
            if (strategy == InvestmentStrategy.Equal)
            {
                int diceComparison = dice[option.TargetIndex].Total.CompareTo(dice[best.TargetIndex].Total);
                if (diceComparison != 0)
                    return diceComparison < 0;
            }

            return option.ExpectedTotalChange * best.Cost > best.ExpectedTotalChange * option.Cost;
        }

        private static IReadOnlyList<int> ChooseFocus(InvestmentStrategy strategy, int diceCount, Random random)
        {
            if (strategy != InvestmentStrategy.FocusOne && strategy != InvestmentStrategy.FocusTwo)
                return Array.Empty<int>();

            int first = random.Next(diceCount);
            if (strategy == InvestmentStrategy.FocusOne)
                return new[] { first };

            int second = random.Next(diceCount - 1);
            return new[] { first, second < first ? second : second + 1 };
        }
    }
}
