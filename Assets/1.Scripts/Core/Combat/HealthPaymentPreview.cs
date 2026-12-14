using System.Numerics;

namespace Game.Core.Combat
{
    public readonly struct HealthPaymentPreview
    {
        public BigInteger HealthAfterPayment { get; }
        public bool WouldBeFatal => HealthAfterPayment <= 0;

        public HealthPaymentPreview(BigInteger currentHealth, BigInteger cost)
        {
            HealthAfterPayment = currentHealth - cost;
        }
    }
}
