using Durak.Contracts;

namespace Durak.Client.MainMenu.Payments
{
    public sealed record PaymentState
    {
        public PaymentState(StorePayment payment, PaymentStage stage, int crystals)
        {
            Payment = payment;
            Stage = stage;
            Crystals = crystals;
        }

        public StorePayment Payment { get; }
        public PaymentStage Stage { get; }
        public int Crystals { get; }
    }
}
