using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Server.IntegrationTests.Support;

internal static class TestPlayers
{
    public static async Task<PlayerId> SignUpAsync(TestServer server, string uid)
    {
        var player = new PlayerId(Guid.NewGuid());
        await server.Players.SignInAsync(player, uid, CancellationToken.None);
        return player;
    }

    public static async Task<(long Coins, int Rating, int Version)> StandingAsync(TestServer server, PlayerId player)
    {
        var profile = await ProfileAsync(server, player);
        return (profile.Coins, profile.Rating, profile.Version);
    }

    public static async Task SetRatingAsync(TestServer server, PlayerId player, int rating)
    {
        await using var database = server.OpenDatabase();
        await database.Players.Where(row => row.Id == player.Value).Select(row => row.Stats).ExecuteUpdateAsync(set => set.SetProperty(stats => stats.Rating, rating));
    }

    public static async Task SetCoinsAsync(TestServer server, PlayerId player, long coins)
    {
        await using var database = server.OpenDatabase();
        await database.Players.Where(row => row.Id == player.Value).Select(row => row.Wallet).ExecuteUpdateAsync(set => set.SetProperty(wallet => wallet.Coins, coins));
    }

    public static async Task SetCrystalsAsync(TestServer server, PlayerId player, long crystals)
    {
        await using var database = server.OpenDatabase();
        await database.Players.Where(row => row.Id == player.Value).Select(row => row.Wallet).ExecuteUpdateAsync(set => set.SetProperty(wallet => wallet.Crystals, crystals));
    }

    public static async Task<PlayerProfile> ProfileAsync(TestServer server, PlayerId player)
    {
        var profile = await server.Players.FindProfileAsync(player, CancellationToken.None);
        Assert.NotNull(profile);
        return profile;
    }
}
