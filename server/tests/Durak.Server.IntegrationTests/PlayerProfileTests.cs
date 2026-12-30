using System.Diagnostics;
using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Durak.Server.IntegrationTests;

public sealed class PlayerProfileTests
{
    [Fact]
    public async Task NewPlayer_GetsAGuestNameAndTheStartingBalance()
    {
        using var server = new TestServer();

        var (client, _, profile) = await server.ReceiveProfileAsync("alice");
        using var _1 = client;

        Assert.Matches("^Guest [1-9][0-9]{3}$", profile.Nickname);
        Assert.Equal((1000, 0, 1000), (profile.Coins, profile.Crystals, profile.Rating));
        Assert.Equal((LookId.EmeraldBack, LookId.GreenFelt), (profile.CardBack, profile.Felt));
    }

    [Fact]
    public async Task Profile_IsTheOneInThePlayersOwnRows()
    {
        using var server = new TestServer();
        var (alice, aliceId) = await server.SignInAsync("alice");
        var (bob, _, bobsProfile) = await server.ReceiveProfileAsync("bob");
        alice.Dispose();
        bob.Dispose();
        await using (var database = server.OpenDatabase())
        {
            var row = database.Players.Where(player => player.Id == aliceId);
            await row.ExecuteUpdateAsync(set => set
                .SetProperty(player => player.Nickname, "Alice")
                .SetProperty(player => player.CardBack, LookId.OnyxBack)
                .SetProperty(player => player.Felt, LookId.MossFelt));
            await row.Select(player => player.Wallet).ExecuteUpdateAsync(set => set
                .SetProperty(wallet => wallet.Coins, 5_000_000_000)
                .SetProperty(wallet => wallet.Crystals, 6_000_000_000));
            await row.Select(player => player.Stats).ExecuteUpdateAsync(set => set.SetProperty(stats => stats.Rating, 1234));
        }

        var (aliceAgain, _, alicesProfile) = await server.ReceiveProfileAsync("alice");
        var (bobAgain, _, bobsProfileAgain) = await server.ReceiveProfileAsync("bob");
        using var _1 = aliceAgain;
        using var _2 = bobAgain;

        Assert.Equal(new ProfileChanged("Alice", 5_000_000_000, 1234, 0, AvatarId.Gentleman, 6_000_000_000, LookId.OnyxBack, LookId.MossFelt), alicesProfile);
        Assert.Equal(bobsProfile, bobsProfileAgain);
    }

    [Fact]
    public async Task Player_IsKnownToTheNextServer()
    {
        using var first = new TestServer();
        var (before, _, profile) = await first.ReceiveProfileAsync("alice");
        before.Dispose();

        using var second = new TestServer((TestServer.DatabaseSetting, first.DatabaseConnection));
        var (after, _, profileAgain) = await second.ReceiveProfileAsync("alice");
        using var _1 = after;

        Assert.Equal(profile, profileAgain);
    }

    [Fact]
    public async Task FirebaseUser_IsStoredWithThePlayer()
    {
        using var server = new TestServer();

        var (client, playerId) = await server.SignInAsync("alice");
        using var _1 = client;

        await using var database = server.OpenDatabase();
        var player = await database.Players.SingleAsync();
        Assert.Equal((playerId, "alice"), (player.Id, player.FirebaseUid));
    }

    [Fact]
    public async Task FirstSignInsAtTheSameTime_MakeOnePlayer()
    {
        using var server = new TestServer();
        var alice = new PlayerId(Guid.NewGuid());

        var profiles = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => server.Players.SignInAsync(alice, "alice", CancellationToken.None)));

        Assert.Single(profiles.Distinct());
        await using var database = server.OpenDatabase();
        Assert.Equal(alice.Value, (await database.Players.SingleAsync()).Id);
    }

    [Fact]
    public async Task UnavailableDatabase_IsNotBlamedOnTheToken()
    {
        using var server = new TestServer();
        await using (var database = server.OpenDatabase())
        {
            await database.Database.EnsureDeletedAsync();
        }

        using var client = await server.ConnectAsync();
        await client.SendHelloAsync(server.Tokens.Issue("alice"));

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task DatabaseThatDoesNotAnswer_KeepsNobodyWaitingPastTheDeadline()
    {
        using var server = new TestServer();
        await using var database = server.OpenDatabase();
        await using var transaction = await database.Database.BeginTransactionAsync();
        await database.Database.ExecuteSqlAsync($"LOCK TABLE players IN ACCESS EXCLUSIVE MODE");
        using var client = await server.ConnectAsync();
        await client.SendHelloAsync(server.Tokens.Issue("alice"));
        await WaitUntilAQueryIsBlockedAsync(database);

        server.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task ChangeDuringTheSignIn_IsInTheProfile()
    {
        using var server = new TestServer();
        var (earlier, playerId) = await server.SignInAsync("alice");
        earlier.Dispose();
        await using var beforeTheWelcome = server.OpenDatabase();
        await using var afterTheWelcome = server.OpenDatabase();
        await using var signInIsHeld = await beforeTheWelcome.Database.BeginTransactionAsync();
        await using var profileIsHeld = await afterTheWelcome.Database.BeginTransactionAsync();
        await beforeTheWelcome.Database.ExecuteSqlAsync($"LOCK TABLE players IN ACCESS EXCLUSIVE MODE");
        using var client = await server.ConnectAsync();
        await client.SendHelloAsync(server.Tokens.Issue("alice"));
        await WaitUntilAQueryIsBlockedAsync(beforeTheWelcome);
        // PostgreSQL grants locks in the order they are asked for: this one comes between the sign-in and the read of the profile.
        var holdTheProfile = afterTheWelcome.Database.ExecuteSqlAsync($"LOCK TABLE players IN ACCESS EXCLUSIVE MODE");
        await WaitUntilAQueryIsBlockedAsync(beforeTheWelcome, queries: 2);
        await signInIsHeld.CommitAsync();
        await holdTheProfile;
        await WaitUntilAQueryIsBlockedAsync(afterTheWelcome);

        server.Messenger.Send(new PlayerId(playerId), new Envelope(MessageType.MatchEnded, 0, []));
        await afterTheWelcome.Players.Select(player => player.Stats).ExecuteUpdateAsync(set => set.SetProperty(stats => stats.Rating, 1234));
        await profileIsHeld.CommitAsync();

        Assert.Equal(MessageType.Welcome, (await client.ReceiveAsync()).Type);
        Assert.Equal(MessageType.MatchEnded, (await client.ReceiveAsync()).Type);
        Assert.Equal(1234, (await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged)).Rating);
    }

    private static async Task WaitUntilAQueryIsBlockedAsync(DurakDbContext database, int queries = 1)
    {
        var waiting = Stopwatch.StartNew();
        while (!await database.Database.SqlQuery<bool>($"SELECT count(*) >= {queries} AS \"Value\" FROM pg_locks WHERE NOT granted AND relation = 'players'::regclass").SingleAsync())
        {
            Assert.True(waiting.Elapsed < TimeSpan.FromSeconds(10), "The server does not read the player.");
            await Task.Delay(1);
        }
    }
}
