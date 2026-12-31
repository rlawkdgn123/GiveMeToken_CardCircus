using System.Numerics;
using Game.Core.Combat;

namespace Game.App.Runs
{
    public sealed partial class RunProgression
    {
        public BigInteger? NextCardRerollCost => Phase == RunPhase.Shop ? run.NextCardRerollCost : null;

        public HealthPaymentPreview? PreviewCardReroll() =>
            Phase == RunPhase.Shop ? run.PreviewCardReroll() : null;

        public bool TryCardReroll(out BigInteger remainingHealth)
        {
            RequirePhase(RunPhase.Shop);
            bool rerolled = run.TryCardReroll(out remainingHealth);
            CheckDeath();
            return rerolled;
        }
    }
}
