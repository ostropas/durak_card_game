namespace Durak.Client.MainMenu.Payments
{
    public sealed record PaymentState
    {
        public PaymentState(PaymentStage stage, int crystals)
        {
            Stage = stage;
            Crystals = crystals;
        }

        public PaymentStage Stage { get; }
        public int Crystals { get; }
    }
}
