namespace Durak.Contracts
{
    /// <summary>Something the shop sells now. Its reward is either crystals or a look, never both.</summary>
    /// <param name="Id">Names the offer. For an offer in <see cref="Currency.Money"/> it is also the product id in every store.</param>
    /// <param name="Currency">What the offer is paid with.</param>
    /// <param name="Price">The price in the currency; for <see cref="Currency.Money"/> in euro cents, and the store's own price is the one to show.</param>
    /// <param name="Crystals">The crystals the player gets; null when the offer is a look.</param>
    /// <param name="Look">The look the player gets; null when the offer is crystals. A client leaves out an offer of a look it does not know.</param>
    public sealed record ShopOffer(
        string Id,
        Currency Currency,
        long Price,
        int? Crystals,
        LookId? Look);
}
