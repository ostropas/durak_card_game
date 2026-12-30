using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Durak.Server.IntegrationTests;

public sealed class MatchRecoveryTests
{
    private const int MovesBeforeTheStop = 5;

    private static readonly Envelope ReturnToTheMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TableId: null)));

    private static readonly Envelope QuickMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TestServer.FreeTable)));

    [Fact]
    public async Task MatchOfAStoppedServer_GoesOnInTheNextOne()
    {
        Guid match;
        MatchUpdate alicesLast;
        MatchUpdate bobsLast;
        string database;
        using (var stopped = new TestServer())
        {
            var (aliceBefore, bobBefore, found) = await StartMatchAsync(stopped);
            using var _1 = aliceBefore;
            using var _2 = bobBefore;
            (alicesLast, bobsLast) = await PlayAsync(aliceBefore, bobBefore, found);
            match = found;
            database = stopped.DatabaseConnection;
        }

        using var server = new TestServer((TestServer.DatabaseSetting, database));
        var signedIn = await Task.WhenAll(server.ReceiveWelcomeAsync("alice"), server.ReceiveWelcomeAsync("bob"));
        using var alice = signedIn[0].Client;
        using var bob = signedIn[1].Client;

        Assert.All(signedIn, player => Assert.Equal(match, player.Welcome.ActiveMatchId));
        AssertSameTable(alicesLast, await ReturnAsync(alice));
        AssertSameTable(bobsLast, await ReturnAsync(bob));

        await alice.SendAsync(Concede(match));

        Assert.Equal(new MatchEnded(match, -16, 0), await alice.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal(new MatchEnded(match, 16, 50), await bob.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
    }

    [Fact]
    public async Task CardTakenBackBeforeTheStop_StaysInTheHandAndPaidFor()
    {
        string database;
        string attacker;
        ProfileChanged paid;
        MatchUpdate last;
        using (var stopped = new TestServer())
        {
            var (alice, bob, _) = await StartMatchAsync(stopped);
            using var _1 = alice;
            using var _2 = bob;
            var opening = (await alice.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot)).AvailableActions;
            attacker = opening.Length > 0 ? "alice" : "bob";
            var client = opening.Length > 0 ? alice : bob;
            if (opening.Length == 0)
            {
                opening = (await bob.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot)).AvailableActions;
            }

            await client.SendAsync(Command(0, opening[0]));
            var offer = Assert.Single((await client.ReceiveAsync<MatchUpdate>(MessageType.MatchUpdate)).AvailableActions, action => action.Kind == MatchActionKind.TakeBack);
            await client.SendAsync(Command(1, offer));
            paid = await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
            last = await client.ReceiveAsync<MatchUpdate>(MessageType.MatchUpdate);
            Assert.Equal(1000 - offer.Price, paid.Coins);
            database = stopped.DatabaseConnection;
        }

        using var server = new TestServer((TestServer.DatabaseSetting, database));
        var (returned, _, profile) = await server.ReceiveProfileAsync(attacker);
        using var _3 = returned;

        Assert.Equal(paid, profile);
        Assert.Equal(6, last.View.Hand.Length);
        AssertSameTable(last, await ReturnAsync(returned));
    }

    [Fact]
    public async Task ServerThatLostAMatchToAnother_SendsItsPlayersThere()
    {
        using var previous = new TestServer();
        var (alice, bob, match) = await StartMatchAsync(previous);
        using var _1 = alice;
        using var _2 = bob;
        await alice.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot);
        using var next = new TestServer((TestServer.DatabaseSetting, previous.DatabaseConnection));

        var (aliceAgain, _) = await next.ReceiveWelcomeAsync("alice");
        using var _3 = aliceAgain;
        await bob.SendAsync(Concede(match));

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await CloseStatusAsync(bob));
        var (bobAgain, welcome) = await next.ReceiveWelcomeAsync("bob");
        using var _4 = bobAgain;
        Assert.Equal(match, welcome.ActiveMatchId);
        await using var database = next.OpenDatabase();
        Assert.False(await database.MatchCommands.AnyAsync(row => row.Command != null));
    }

    [Fact]
    public async Task MatchWhoseResultIsMissing_GetsItAtTheNextSignIn()
    {
        using var server = new TestServer();
        var match = await LeaveMatchAsync(server);
        await server.Log.AppendAsync(match, 1, 0, new GameCommand.Concede(), CancellationToken.None);

        var (client, welcome) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = client;

        Assert.Null(welcome.ActiveMatchId);
        await using var database = server.OpenDatabase();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!await database.Matches.AnyAsync(row => row.EndedAt != null, limit.Token))
        {
            await Task.Delay(10, limit.Token);
        }

        client.Dispose();
        var (again, _, profile) = await server.ReceiveProfileAsync("alice");
        using var _2 = again;
        Assert.Equal((1000, 984, 1), (profile.Coins, profile.Rating, profile.Version));
    }

    [Fact]
    public async Task MatchOfOtherRules_IsVoidEverywhere()
    {
        using var previous = new TestServer();
        var (alice, bob, match) = await StartMatchAsync(previous);
        using var _1 = alice;
        using var _2 = bob;
        await alice.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot);
        await using var database = previous.OpenDatabase();
        await database.Matches.ExecuteUpdateAsync(set => set.SetProperty(row => row.RulesVersion, DurakGame.RulesVersion + 1));
        using var next = new TestServer((TestServer.DatabaseSetting, previous.DatabaseConnection));

        var (aliceAgain, welcome, profile) = await next.ReceiveProfileAsync("alice");
        using var _3 = aliceAgain;
        await bob.SendAsync(Concede(match));

        Assert.Null(welcome.ActiveMatchId);
        Assert.Equal((1000, 1000, 0), (profile.Coins, profile.Rating, profile.Version));
        Assert.Equal(WebSocketCloseStatus.InternalServerError, await CloseStatusAsync(bob));
        var stored = await database.Matches.AsNoTracking().Include(row => row.Participants).SingleAsync();
        Assert.NotNull(stored.EndedAt);
        Assert.All(stored.Participants, participant => Assert.Null(participant.Outcome));
    }

    [Fact]
    public async Task MatchWithAnUnreadableMove_LetsThePlayerIn()
    {
        using var server = new TestServer();
        var match = await LeaveMatchAsync(server);
        await using var database = server.OpenDatabase();
        database.MatchCommands.Add(new LoggedCommand { MatchId = match, Seq = 1, Seat = 0, Command = "Transfer Six-Clubs" });
        await database.SaveChangesAsync();

        var (client, welcome) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = client;

        Assert.Null(welcome.ActiveMatchId);
        Assert.NotNull((await database.Matches.AsNoTracking().SingleAsync()).EndedAt);
    }

    [Fact]
    public async Task MatchBeforeALaterOne_IsVoidForBothPlayers()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var bob = await SignUpAsync(server, "bob");
        var shared = await DealAsync(server, minute: 0, alice, bob);
        var later = await DealAsync(server, minute: 1, alice, null);
        await server.Matches.RecordAsync(new MatchResult(later, DateTimeOffset.UnixEpoch, [new SeatResult(alice, SeatOutcome.Won), new SeatResult(null, SeatOutcome.Lost)]));

        var (client, welcome) = await server.ReceiveWelcomeAsync("bob");
        using var _1 = client;

        Assert.Null(welcome.ActiveMatchId);
        Assert.Null(await server.Log.FindUnfinishedAsync(bob, CancellationToken.None));
        await using var database = server.OpenDatabase();
        Assert.All(await database.MatchParticipants.Where(row => row.MatchId == shared).ToListAsync(), row => Assert.Null(row.RatingDelta));
    }

    [Fact]
    public async Task OfTwoUnfinishedMatches_TheLaterGoesOn()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var later = await DealAsync(server, minute: 1, alice, null);
        var earlier = await DealAsync(server, minute: 0, alice, null);
        await server.Log.AppendAsync(earlier, 1, 0, new GameCommand.Concede(), CancellationToken.None);

        var (client, welcome) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = client;

        Assert.Equal(later, welcome.ActiveMatchId);
    }

    [Fact]
    public async Task TakenNumber_CannotBeTakenOver()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = await DealAsync(server, minute: 0, alice, null);
        await server.Log.AppendAsync(match, 1, 0, new GameCommand.Take(), CancellationToken.None);

        Assert.False(await server.Log.TryTakeOverAsync(match, 1, CancellationToken.None));
        Assert.Null(await server.Log.TryVoidAsync(match, 1, CancellationToken.None));
        Assert.True(await server.Log.TryTakeOverAsync(match, 2, CancellationToken.None));
        Assert.Equal(2, (await server.Log.FindUnfinishedAsync(alice, CancellationToken.None))?.StateVersion);
    }

    [Fact]
    public async Task MatchWithAResult_CannotBeVoided()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = await DealAsync(server, minute: 0, alice, null);
        var endedAt = DateTimeOffset.UnixEpoch.AddMinutes(5);
        await server.Matches.RecordAsync(new MatchResult(match, endedAt, [new SeatResult(alice, SeatOutcome.Won), new SeatResult(null, SeatOutcome.Lost)]));

        Assert.Null(await server.Log.TryVoidAsync(match, 1, CancellationToken.None));

        await using var database = server.OpenDatabase();
        Assert.Equal(endedAt, (await database.Matches.SingleAsync()).EndedAt);
    }

    [Fact]
    public async Task Migration_VoidsOnlyTheMatchesNobodyCanStillPlay()
    {
        var options = new DbContextOptionsBuilder<DurakDbContext>().UseNpgsql(TestDatabase.NewConnection()).UseSnakeCaseNamingConvention().Options;
        await using var database = new DurakDbContext(options);
        var migrator = database.GetService<IMigrator>();
        await migrator.MigrateAsync("MatchCommands");
        var (ended, leftover, running) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await database.Database.ExecuteSqlAsync($"""
            INSERT INTO matches (id, seed, started_at, ended_at) VALUES
                ({ended}, '', now() - interval '1 day', {DateTimeOffset.UnixEpoch}),
                ({leftover}, '', now() - interval '1 day', NULL),
                ({running}, '', now() - interval '5 minutes', NULL)
            """);

        await migrator.MigrateAsync();

        var after = await database.Matches.AsNoTracking().ToDictionaryAsync(match => match.Id, match => match.EndedAt);
        Assert.Equal(DateTimeOffset.UnixEpoch, after[ended]);
        Assert.NotNull(after[leftover]);
        Assert.Null(after[running]);
    }

    [Fact]
    public async Task ResultOfAVoidMatch_ChangesNothing()
    {
        using var server = new TestServer();
        var match = await LeaveMatchAsync(server);
        var (client, player) = await server.SignInAsync("bob");
        using var _1 = client;
        Assert.NotNull(await server.Log.TryVoidAsync(match, 1, CancellationToken.None));

        var rewards = await server.Matches.RecordAsync(new MatchResult(match, DateTimeOffset.UnixEpoch, [new SeatResult(new PlayerId(player), SeatOutcome.Lost), new SeatResult(null, SeatOutcome.Won)]));

        Assert.Empty(rewards);
    }

    [Fact]
    public async Task MatchThatCannotBeRead_IsNotLostToThePlayer()
    {
        using var server = new TestServer();
        var match = await LeaveMatchAsync(server);
        await using var database = server.OpenDatabase();
        await database.Database.ExecuteSqlAsync($"ALTER TABLE match_commands RENAME TO lost_commands");

        using var refused = await server.ConnectAsync();
        await refused.SendHelloAsync(server.Tokens.Issue("alice"));
        Assert.Equal(WebSocketCloseStatus.InternalServerError, await refused.ReceiveCloseAsync());

        await database.Database.ExecuteSqlAsync($"ALTER TABLE lost_commands RENAME TO match_commands");
        var (client, welcome) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = client;
        Assert.Equal(match, welcome.ActiveMatchId);
    }

    private static async Task<Guid> LeaveMatchAsync(TestServer server)
    {
        return await DealAsync(server, minute: 0, await SignUpAsync(server, "alice"), null);
    }

    private static async Task<PlayerId> SignUpAsync(TestServer server, string uid)
    {
        var (client, player) = await server.SignInAsync(uid);
        client.Dispose();
        return new PlayerId(player);
    }

    private static async Task<Guid> DealAsync(TestServer server, int minute, params PlayerId?[] seats)
    {
        var match = Guid.NewGuid();
        await server.Log.OpenAsync(new MatchHeader(match, new byte[SeededRandomSource.SeedLength], DateTimeOffset.UnixEpoch.AddMinutes(minute), seats, TestServer.FreeMatchTable), CancellationToken.None);
        return match;
    }

    private static async Task<(TestClient Alice, TestClient Bob, Guid Match)> StartMatchAsync(TestServer server)
    {
        var (alice, _) = await server.SignInAsync("alice");
        var (bob, _) = await server.SignInAsync("bob");
        await alice.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        var match = (await alice.ReceiveAsync<MatchFound>(MessageType.MatchFound)).MatchId;
        await bob.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        var ready = new Envelope(MessageType.TableReady, 2, ProtocolSerializer.Serialize(new TableReady(match)));
        await alice.SendAsync(ready);
        await bob.SendAsync(ready);
        return (alice, bob, match);
    }

    private static async Task<(MatchUpdate Alice, MatchUpdate Bob)> PlayAsync(TestClient alice, TestClient bob, Guid match)
    {
        TestClient[] clients = [alice, bob];
        var snapshots = await Task.WhenAll(clients.Select(client => client.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot)));
        MatchAction[][] actions = [.. snapshots.Select(snapshot => MovesForward(snapshot.AvailableActions))];
        MatchUpdate[] updates = [];
        for (var version = 0; version < MovesBeforeTheStop; version++)
        {
            var seat = Array.FindIndex(actions, available => available.Length > 0);
            await clients[seat].SendAsync(Command(version, actions[seat][0]));
            updates = await Task.WhenAll(clients.Select(client => client.ReceiveAsync<MatchUpdate>(MessageType.MatchUpdate)));
            actions = [.. updates.Select(update => MovesForward(update.AvailableActions))];
        }

        return (updates[0], updates[1]);
    }

    private static MatchAction[] MovesForward(MatchAction[] available)
    {
        return [.. available.Where(action => action.Kind != MatchActionKind.TakeBack)];
    }

    private static Envelope Command(int version, MatchAction action)
    {
        return action.Kind switch
        {
            MatchActionKind.Attack => new Envelope(MessageType.Attack, 3, ProtocolSerializer.Serialize(new Attack(version, action.Card))),
            MatchActionKind.Defend => new Envelope(MessageType.Defend, 3, ProtocolSerializer.Serialize(new Defend(version, action.AttackCard, action.Card))),
            MatchActionKind.Transfer => new Envelope(MessageType.Transfer, 3, ProtocolSerializer.Serialize(new Transfer(version, action.Card))),
            MatchActionKind.Take => new Envelope(MessageType.Take, 3, ProtocolSerializer.Serialize(new Take(version))),
            MatchActionKind.Done => new Envelope(MessageType.Done, 3, ProtocolSerializer.Serialize(new Done(version))),
            MatchActionKind.TakeBack => new Envelope(MessageType.TakeBack, 3, ProtocolSerializer.Serialize(new TakeBack(version))),
            _ => throw new InvalidOperationException($"Unknown action {action.Kind}."),
        };
    }

    private static async Task<MatchSnapshot> ReturnAsync(TestClient client)
    {
        await client.SendAsync(ReturnToTheMatch);
        return await client.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot);
    }

    private static void AssertSameTable(MatchUpdate before, MatchSnapshot after)
    {
        Assert.Equal(before.StateVersion + 1, after.StateVersion);
        Assert.Equivalent(before.View, after.View, strict: true);
        Assert.Equivalent(before.AvailableActions, after.AvailableActions, strict: true);
    }

    private static Envelope Concede(Guid match)
    {
        return new Envelope(MessageType.Concede, 4, ProtocolSerializer.Serialize(new Concede(match)));
    }

    private static async Task<WebSocketCloseStatus?> CloseStatusAsync(TestClient client)
    {
        while (await client.TryReceiveAsync() is not null)
        {
        }

        return await client.ReceiveCloseAsync();
    }
}
