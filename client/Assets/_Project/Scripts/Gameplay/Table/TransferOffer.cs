using Durak.Contracts;

namespace Durak.Client.Gameplay.Table
{
    public readonly struct TransferOffer
    {
        public TransferOffer(Rank rank, bool isTarget)
        {
            Rank = rank;
            IsTarget = isTarget;
        }

        public Rank Rank { get; }

        // The selected hand card can transfer the attack.
        public bool IsTarget { get; }
    }
}
