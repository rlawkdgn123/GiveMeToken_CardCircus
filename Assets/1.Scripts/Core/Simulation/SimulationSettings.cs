using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Shop;

namespace Game.Core.Simulation
{
    public sealed class SimulationSettings
    {
        public SimulationSettings(ShopSettings shop, IEnumerable<int> independentBudgets, IEnumerable<int> reserveHealth)
        {
            Shop = shop ?? throw new ArgumentNullException(nameof(shop));
            IndependentBudgets = Array.AsReadOnly(independentBudgets.ToArray());
            ReserveHealth = Array.AsReadOnly(reserveHealth.ToArray());

            if (IndependentBudgets.Count != shop.VisitCount || IndependentBudgets.Any(value => value < 0))
                throw new ArgumentException("Supply a nonnegative independent budget for each shop visit.", nameof(independentBudgets));
            if (ReserveHealth.Count != shop.PhaseCount || ReserveHealth.Any(value => value < 0))
                throw new ArgumentException("Supply a nonnegative health reserve for each shop phase.", nameof(reserveHealth));
        }

        public ShopSettings Shop { get; }
        public IReadOnlyList<int> IndependentBudgets { get; }
        public IReadOnlyList<int> ReserveHealth { get; }
    }
}
