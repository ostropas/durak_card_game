using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal static class TestProfiles
{
    public static readonly PublicProfile Alices = new("Alice", AvatarId.Dancer);
    public static readonly PublicProfile Bobs = new("Bob", AvatarId.Captain);

    private static readonly PublicProfile AnyoneElses = new("Somebody", AvatarId.Merchant);

    public static SeatedPlayer Seat(PlayerId player, object connection)
    {
        return new SeatedPlayer(new Participant(player, connection), Of(player));
    }

    public static PublicProfile Of(PlayerId player)
    {
        return player == HostedDuel.Alice ? Alices : player == HostedDuel.Bob ? Bobs : AnyoneElses;
    }
}
