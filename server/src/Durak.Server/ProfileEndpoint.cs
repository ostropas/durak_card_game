using System.Security.Claims;
using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;

namespace Durak.Server;

internal static class ProfileEndpoint
{
    public static async Task<IResult> PutAsync(PublicProfile chosen, ClaimsPrincipal user, PlayerStore players, IPlayerMessenger messenger, CancellationToken aborted)
    {
        if (!NicknameRules.IsValid(chosen.Nickname) || !Enum.IsDefined(chosen.Avatar))
        {
            return Results.BadRequest();
        }

        var player = IdTokenVerifier.PlayerOf(user);
        if (await players.ChangeAsync(player, chosen, aborted) is not { } profile)
        {
            return Results.NotFound();
        }

        messenger.Send(player, profile.ToEnvelope());
        return Results.NoContent();
    }
}
