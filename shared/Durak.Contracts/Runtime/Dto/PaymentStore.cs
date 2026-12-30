namespace Durak.Contracts
{
    /// <summary>A store that takes money for crystals. Values are part of the protocol: append only.</summary>
    public enum PaymentStore
    {
        /// <summary>Takes no money. Its proof is a <see cref="TestPayment"/> as JSON with camelCase names.</summary>
        Test = 0
    }
}
