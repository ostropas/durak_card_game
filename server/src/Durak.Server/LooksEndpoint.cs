using System.Security.Claims;
using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;

namespace Durak.Server;

internal static class LooksEndpoint
{
    public static async Task<IResult> PutAsync(ChosenLook chosen, ClaimsPrincipal user, ShopStore shop, IPlayerMessenger messenger, CancellationToken aborted)
    {
        var player = IdTokenVerifier.PlayerOf(user);
        if (await shop.UseAsync(player, chosen.Look, aborted) is not { } profile)
        {
            return Results.BadRequest();
        }

        messenger.Send(player, profile.ToEnvelope());
        return Results.NoContent();
    }
}
