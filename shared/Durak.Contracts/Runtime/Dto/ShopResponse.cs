namespace Durak.Contracts
{
    /// <summary>The answer to <c>GET /v1/shop</c>, as JSON with camelCase names.</summary>
    /// <param name="Offers">Every offer that is open now, in the order of the shelves. An offer of a look the player already owns is in it too.</param>
    /// <param name="OwnedLooks">Every look the player may use, those every player has included.</param>
    public sealed record ShopResponse(
        ShopOffer[] Offers,
        LookId[] OwnedLooks);
}
