using System.Security.Claims;
using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;

namespace Durak.Server;

internal static class CheatEndpoint
{
    public static async Task<IResult> PostAsync(Cheat cheat, ClaimsPrincipal user, CheatStore cheats, IPlayerMessenger messenger, CancellationToken aborted)
    {
        if (cheat.Coins < 0 || cheat.Crystals < 0 || cheat.Rating < 0)
        {
            return Results.BadRequest();
        }

        var player = IdTokenVerifier.PlayerOf(user);
        if (await cheats.ApplyAsync(player, cheat, aborted) is not { } profile)
        {
            return Results.NotFound();
        }

        messenger.Send(player, profile.ToEnvelope());
        return Results.NoContent();
    }
}
