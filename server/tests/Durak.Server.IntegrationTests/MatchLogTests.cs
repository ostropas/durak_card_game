using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Durak.Server.IntegrationTests;

public sealed class MatchLogTests
{
    private const int Seed = 1;

    private static readonly Envelope QuickMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TestServer.FreeTable)));

    [Fact]
    public async Task StoredMatch_ReplaysToTheEndThePlayerSaw()
    {
        using var server = new TestServer(
            ("Matches:BotDelay", "00:00:00"),
            ("Matches:MinBotThinkTime", "00:00:00"),
            ("Matches:MaxBotThinkTime", "00:00:00"),
            ("Matches:TakeBackTime", "00:00:00"),
            ("Realtime:MaxMessagesPerSecond", "10000"));
        var (client, player) = await server.SignInAsync("alice");
        using var _1 = client;
        await client.SendAsync(QuickMatch);
        var (found, end) = await new RandomClient(client.ReceiveAsync, envelope => _ = client.SendAsync(envelope), Seed).PlayAsync();

        await client.ReceiveAsync<MatchEnded>(MessageType.MatchEnded);
        await using var database = server.OpenDatabase();
        await database.Matches.ExecuteUpdateAsync(set => set.SetProperty(row => row.EndedAt, (DateTimeOffset?)null));

        var stored = await server.Log.FindUnfinishedAsync(new PlayerId(player), CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal((found.MatchId, DurakGame.RulesVersion), (stored.Header.MatchId, stored.RulesVersion));
        Assert.Equal([new PlayerId(player), null], stored.Header.Seats);
        Assert.Equal(Enumerable.Range(1, stored.StateVersion), await database.MatchCommands.OrderBy(row => row.Seq).Select(row => row.Seq).ToListAsync());
        var game = stored.Replay();
        Assert.NotNull(game);
        var view = game.GetViewFor(game.Seats[0]);
        Assert.Equal(GamePhase.Finished, view.Phase);
        Assert.Equal(end.CardCounts, view.Seats.Select(seat => seat.CardCount));
        Assert.Equal(end.Loser, view.Loser is { } loser ? game.Seats.ToList().IndexOf(loser) : null);
    }

    [Fact]
    public async Task EveryCommand_IsReadAsItWasWritten()
    {
        using var server = new TestServer();
        var (client, player) = await server.SignInAsync("alice");
        using var _1 = client;
        var match = Guid.NewGuid();
        await server.Log.OpenAsync(new Matches.MatchHeader(match, [1, 2, 3], DateTimeOffset.UnixEpoch, [new PlayerId(player), null], TestServer.FreeMatchTable), CancellationToken.None);
        GameCommand[] commands =
        [
            new GameCommand.Attack(new(Domain.Rank.Ten, Domain.Suit.Hearts)),
            new GameCommand.Defend(new(Domain.Rank.Ten, Domain.Suit.Hearts), new(Domain.Rank.Six, Domain.Suit.Spades)),
            new GameCommand.Transfer(new(Domain.Rank.Ten, Domain.Suit.Clubs)),
            new GameCommand.Take(),
            new GameCommand.Done(),
            new GameCommand.TakeBack(),
            new GameCommand.Concede(),
        ];

        for (var index = 0; index < commands.Length; index++)
        {
            await server.Log.AppendAsync(match, index + 1, index % 2, commands[index], CancellationToken.None);
        }

        var stored = await server.Log.FindUnfinishedAsync(new PlayerId(player), CancellationToken.None);
        Assert.Equal(commands.Select((command, index) => new Matches.StoredMove(index % 2, command)), stored?.Moves);
    }

    [Fact]
    public async Task StoredMatch_HoldsTheProfilesItsPlayersHaveNow()
    {
        using var server = new TestServer();
        var alice = await TestPlayers.SignUpAsync(server, "alice");
        var bob = await TestPlayers.SignUpAsync(server, "bob");
        await server.Log.OpenAsync(new Matches.MatchHeader(Guid.NewGuid(), [1, 2, 3], DateTimeOffset.UnixEpoch, [bob, alice], TestServer.FreeMatchTable), CancellationToken.None);
        PublicProfile alicesChoice = new("Alice", AvatarId.Dancer);
        PublicProfile bobsChoice = new("Bob", AvatarId.Captain);
        await server.Players.ChangeAsync(alice, alicesChoice, CancellationToken.None);
        await server.Players.ChangeAsync(bob, bobsChoice, CancellationToken.None);

        var stored = await server.Log.FindUnfinishedAsync(alice, CancellationToken.None);

        Assert.Equal((alicesChoice, bobsChoice), (stored?.Profiles[alice], stored?.Profiles[bob]));
    }

    [Fact]
    public async Task SecondCommandWithTheSameNumber_IsRefused()
    {
        using var server = new TestServer();
        var (client, player) = await server.SignInAsync("alice");
        using var _1 = client;
        var match = Guid.NewGuid();
        await server.Log.OpenAsync(new Matches.MatchHeader(match, [1, 2, 3], DateTimeOffset.UnixEpoch, [new PlayerId(player), null], TestServer.FreeMatchTable), CancellationToken.None);
        await server.Log.AppendAsync(match, 1, 0, new GameCommand.Take(), CancellationToken.None);

        await Assert.ThrowsAsync<DbUpdateException>(() => server.Log.AppendAsync(match, 1, 1, new GameCommand.Done(), CancellationToken.None));

        var stored = await server.Log.FindUnfinishedAsync(new PlayerId(player), CancellationToken.None);
        Assert.Equal([new Matches.StoredMove(0, new GameCommand.Take())], stored?.Moves);
    }

    [Fact]
    public async Task MatchThatCannotBeLogged_ClosesTheConnectionsOfItsPlayers()
    {
        using var server = new TestServer();
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;
        await alice.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        var match = (await alice.ReceiveAsync<MatchFound>(MessageType.MatchFound)).MatchId;
        await bob.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        await using var database = server.OpenDatabase();
        await database.Database.ExecuteSqlAsync($"ALTER TABLE match_commands RENAME TO lost_commands");

        await alice.SendAsync(new Envelope(MessageType.Concede, 2, ProtocolSerializer.Serialize(new Concede(match))));

        await alice.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot);
        await bob.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot);
        Assert.Equal(WebSocketCloseStatus.InternalServerError, await alice.ReceiveCloseAsync());
        Assert.Equal(WebSocketCloseStatus.InternalServerError, await bob.ReceiveCloseAsync());
    }
}
