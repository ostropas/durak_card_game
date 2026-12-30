namespace Durak.Contracts
{
    /// <summary>
    /// The body of <c>POST /v1/shop/payments</c>, as JSON with camelCase names: a store's proof that a player paid for crystals.
    /// The server answers 204 when the crystals are in the wallet, also when the proof was sent before; the client may then finish the payment in the store.
    /// It answers 400 when it does not accept the store or the proof.
    /// </summary>
    /// <param name="Store">The store that took the money.</param>
    /// <param name="Proof">What the store gave the client, unchanged. Only the store's verifier on the server reads it.</param>
    public sealed record StorePayment(
        PaymentStore Store,
        string Proof);
}
