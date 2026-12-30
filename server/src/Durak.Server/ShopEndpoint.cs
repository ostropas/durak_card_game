using System.Security.Claims;
using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;
using Microsoft.Extensions.Options;

namespace Durak.Server;

internal static class ShopEndpoint
{
    public static async Task<ShopResponse> GetAsync(ClaimsPrincipal user, ShopStore shop, CancellationToken aborted)
    {
        var offers = await shop.ListOpenAsync(aborted);
        var looks = await shop.ListLooksAsync(IdTokenVerifier.PlayerOf(user), aborted);
        return new ShopResponse([.. offers.Select(ToShopOffer)], [.. looks]);
    }

    public static async Task<IResult> BuyAsync(ShopPurchase purchase, ClaimsPrincipal user, ShopStore shop, IPlayerMessenger messenger, CancellationToken aborted)
    {
        var player = IdTokenVerifier.PlayerOf(user);
        switch (await shop.BuyAsync(player, purchase.OfferId, aborted))
        {
            case PurchaseOutcome.Owned(var profile):
                messenger.Send(player, profile.ToEnvelope());
                return Results.NoContent();

            case PurchaseOutcome.NotCovered:
                return Results.Conflict();

            default:
                return Results.NotFound();
        }
    }

    public static async Task<IResult> PayAsync(
        StorePayment payment,
        IEnumerable<IPaymentVerifier> verifiers,
        IOptions<PaymentOptions> options,
        ShopStore shop,
        IPlayerMessenger messenger,
        CancellationToken aborted)
    {
        var verifier = verifiers.SingleOrDefault(candidate => candidate.Store == payment.Store && options.Value.Stores.GetValueOrDefault(candidate.Store));
        if (verifier is null || payment.Proof is null || await verifier.VerifyAsync(payment.Proof, aborted) is not { } verified)
        {
            return Results.BadRequest();
        }

        if (await shop.PayOutAsync(payment.Store, verified, aborted) is not { } profile)
        {
            return Results.BadRequest();
        }

        messenger.Send(verified.Player, profile.ToEnvelope());
        return Results.NoContent();
    }

    private static ShopOffer ToShopOffer(Offer offer)
    {
        return new ShopOffer(offer.Id, offer.Currency, offer.Price, offer.Crystals, offer.Look);
    }
}
