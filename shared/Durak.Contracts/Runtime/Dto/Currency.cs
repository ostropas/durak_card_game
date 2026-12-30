namespace Durak.Contracts
{
    /// <summary>What an offer is paid with. Values are part of the protocol: append only.</summary>
    public enum Currency
    {
        Coins = 0,
        Crystals = 1,

        /// <summary>Real money, taken by a <see cref="PaymentStore"/>.</summary>
        Money = 2
    }
}
