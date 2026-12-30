namespace Durak.Contracts
{
    /// <summary>
    /// The body of <c>POST /v1/shop/purchases</c>, as JSON with camelCase names: buys a look for coins or crystals and puts it to use.
    /// The server answers 204 and sends <see cref="ProfileChanged"/>; a repeat for a look the player owns also gets 204 and costs nothing.
    /// It answers 404 when no offer with this id is open for coins or crystals, and 409 when the wallet does not cover the price.
    /// </summary>
    /// <param name="OfferId">The <see cref="ShopOffer.Id"/> of an offer in coins or crystals.</param>
    public sealed record ShopPurchase(string OfferId);
}
