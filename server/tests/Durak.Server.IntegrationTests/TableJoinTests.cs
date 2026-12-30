using System.Net;
using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using static Durak.Server.IntegrationTests.Support.TestCatalog;

namespace Durak.Server.IntegrationTests;

public sealed class TableJoinTests
{
    private const long Entry = 300;
    private const long Prize = 500;

    [Theory]
    [InlineData(QueueRefusalReason.TableClosed)]
    [InlineData(QueueRefusalReason.RatingTooLow)]
    [InlineData(QueueRefusalReason.NotEnoughCoins)]
    [InlineData(QueueRefusalReason.NoRunningMatch)]
    public async Task RefusedJoin_IsAnsweredWithItsRequestIdAndTheReason(QueueRefusalReason reason)
    {
        using var server = new TestServer();
        int? table = reason switch
        {
            QueueRefusalReason.TableClosed => await server.AddTableAsync(Entry, Prize, closesAt: server.Time.GetUtcNow()),
            QueueRefusalReason.RatingTooLow => await server.AddTableAsync(Entry, Prize, minRating: 1001),
            QueueRefusalReason.NotEnoughCoins => await server.AddTableAsync(1001, 2000),
            _ => null,
        };
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(Join(table, requestId: 42));

        var refusal = await client.ReceiveAsync();
        Assert.Equal((MessageType.QueueRefused, 42u), (refusal.Type, refusal.RequestId));
        Assert.Equal(new QueueRefused(reason), ProtocolSerializer.Deserialize<QueueRefused>(refusal.Payload));
    }

    [Fact]
    public async Task TableTheCatalogDoesNotHave_IsClosed()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(Join(int.MaxValue));

        Assert.Equal(new QueueRefused(QueueRefusalReason.TableClosed), await client.ReceiveAsync<QueueRefused>(MessageType.QueueRefused));
    }

    [Fact]
    public async Task TableThatOpens_LetsThePlayerIn()
    {
        using var server = new TestServer(("Matches:BotDelay", "00:00:00"));
        var opens = server.Time.GetUtcNow().AddSeconds(5);
        var table = await server.AddTableAsync(Entry, Prize, opensAt: opens);
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;
        await client.SendAsync(Join(table));
        await client.ReceiveAsync<QueueRefused>(MessageType.QueueRefused);

        server.Time.SetUtcNow(opens);
        await client.SendAsync(Join(table));

        Assert.Equal(table, (await client.ReceiveAsync<MatchFound>(MessageType.MatchFound)).TableId);
    }

    [Fact]
    public async Task EventOnlyTable_LetsPlayersInOnlyDuringItsEvent()
    {
        using var server = new TestServer(("Matches:BotDelay", "00:00:00"));
        var starts = server.Time.GetUtcNow().AddSeconds(5);
        var table = await server.AddTableAsync(Entry, Prize, eventOnly: true);
        var otherTable = await server.AddTableAsync(Entry, Prize, eventOnly: true);
        await server.AddEventAsync(otherTable, server.Time.GetUtcNow(), starts.AddSeconds(10));
        await server.AddEventAsync(table, starts, starts.AddSeconds(5));
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;

        await alice.SendAsync(Join(table));
        var before = await alice.ReceiveAsync<QueueRefused>(MessageType.QueueRefused);
        server.Time.SetUtcNow(starts);
        await alice.SendAsync(Join(table));
        var found = await alice.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        server.Time.SetUtcNow(starts.AddSeconds(5));
        await bob.SendAsync(Join(table));
        var after = await bob.ReceiveAsync<QueueRefused>(MessageType.QueueRefused);

        Assert.Equal(table, found.TableId);
        Assert.Equal((QueueRefusalReason.TableClosed, QueueRefusalReason.TableClosed), (before.Reason, after.Reason));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EventAtATableItsOwnWindowHasClosed_DoesNotOpenIt(bool eventOnly)
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var table = await server.AddTableAsync(Entry, Prize, closesAt: now, eventOnly: eventOnly);
        await server.AddEventAsync(table, now, now.AddHours(1));
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(Join(table));

        Assert.Equal(new QueueRefused(QueueRefusalReason.TableClosed), await client.ReceiveAsync<QueueRefused>(MessageType.QueueRefused));
        Assert.Empty((await ReadCatalogAsync(server)).Events);
    }

    [Fact]
    public async Task MatchDealtInAHappyHour_PaysTheRaisedPrizeAlsoAfterIt()
    {
        using var server = new TestServer();
        var ends = server.Time.GetUtcNow().AddSeconds(5);
        var table = await server.AddTableAsync(Entry, Prize);
        var otherTable = await server.AddTableAsync(Entry, Prize);
        await server.AddEventAsync(otherTable, server.Time.GetUtcNow(), ends, boostPrize: Prize + 80);
        var happyHour = await server.AddEventAsync(table, server.Time.GetUtcNow(), ends, boostPrize: Prize + 60);
        var (alice, bob, match) = await DealAsync(server, table);
        using var _1 = alice;
        using var _2 = bob;
        await ProfileAsync(alice);
        await ProfileAsync(bob);

        server.Time.SetUtcNow(ends);
        await alice.SendAsync(Concede(match));

        Assert.Equal(new MatchEnded(match, 16, Prize + 60), await bob.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal(1000 - Entry + Prize + 60, (await ProfileAsync(bob)).Coins);
        Assert.Equal(happyHour, await EventOfAsync(server, match));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SearchThatOutlastsTheEvent_IsDealtAtTheTablesOwnPrize(bool eventOnly)
    {
        using var server = new TestServer();
        var ends = server.Time.GetUtcNow().AddSeconds(5);
        var table = await server.AddTableAsync(Entry, Prize, eventOnly: eventOnly);
        await server.AddEventAsync(table, server.Time.GetUtcNow(), ends, boostPrize: Prize + 60);
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;
        var match = await MeetAsync(alice, bob, table);

        server.Time.SetUtcNow(ends);
        await SitDownAsync(alice, bob, match);
        await ProfileAsync(bob);
        await alice.SendAsync(Concede(match));

        Assert.Equal(new MatchEnded(match, 16, Prize), await bob.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Null(await EventOfAsync(server, match));
    }

    [Fact]
    public async Task Stake_IsPaidAtTheDealAndWonAtTheEnd()
    {
        using var server = new TestServer();
        var (alice, bob, match) = await DealAsync(server, await server.AddTableAsync(Entry, Prize, turnSeconds: 12));
        using var _1 = alice;
        using var _2 = bob;

        var (alicesEntry, bobsEntry) = (await ProfileAsync(alice), await ProfileAsync(bob));
        var clock = Assert.Single((await alice.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot)).Clocks);
        await alice.SendAsync(Concede(match));

        Assert.Equal((700, 1), (alicesEntry.Coins, alicesEntry.Version));
        Assert.Equal((700, 1), (bobsEntry.Coins, bobsEntry.Version));
        Assert.Equal(12_000, clock.TurnMilliseconds);
        Assert.Equal(new MatchEnded(match, -16, 0), await alice.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal(new MatchEnded(match, 16, Prize), await bob.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal((700, 1200), ((await ProfileAsync(alice)).Coins, (await ProfileAsync(bob)).Coins));
    }

    [Fact]
    public async Task MatchOfAStoppedServer_IsNotPaidForAgain()
    {
        string database;
        int table;
        Guid match;
        using (var stopped = new TestServer())
        {
            table = await stopped.AddTableAsync(Entry, Prize, turnSeconds: 12);
            (var aliceBefore, var bobBefore, match) = await DealAsync(stopped, table);
            await ProfileAsync(aliceBefore);
            aliceBefore.Dispose();
            bobBefore.Dispose();
            database = stopped.DatabaseConnection;
        }

        using var server = new TestServer((TestServer.DatabaseSetting, database));
        var (alice, welcome, profile) = await server.ReceiveProfileAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;
        await alice.SendAsync(Join(null));
        var found = await alice.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        var clock = Assert.Single((await alice.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot)).Clocks);
        await bob.SendAsync(Concede(match));

        Assert.Equal((match, 700), (welcome.ActiveMatchId, profile.Coins));
        Assert.Equal((match, table), (found.MatchId, found.TableId));
        Assert.Equal(12_000, clock.TurnMilliseconds);
        Assert.Equal(new MatchEnded(match, 16, Prize), await alice.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal(1200, (await ProfileAsync(alice)).Coins);
    }

    [Fact]
    public async Task PlayerWhoseMatchIsVoid_SignsInWithTheEntryBack()
    {
        using var server = new TestServer();
        var (client, player) = await server.SignInAsync("alice");
        client.Dispose();
        var table = await server.AddTableAsync(Entry, Prize);
        await server.Log.OpenAsync(
            new MatchHeader(Guid.NewGuid(), new byte[SeededRandomSource.SeedLength], DateTimeOffset.UnixEpoch, [new PlayerId(player), null], new MatchTable(table, TimeSpan.FromSeconds(30))),
            CancellationToken.None);
        await using var database = server.OpenDatabase();
        await database.Matches.ExecuteUpdateAsync(set => set.SetProperty(row => row.RulesVersion, DurakGame.RulesVersion + 1));

        var (again, welcome, profile) = await server.ReceiveProfileAsync("alice");
        using var _1 = again;

        Assert.Null(welcome.ActiveMatchId);
        Assert.Equal((1000, 1000, 2), (profile.Coins, profile.Rating, profile.Version));
    }

    [Fact]
    public async Task DealOnePlayerCannotPayAnyMore_SendsBothAwayAndChargesNobody()
    {
        using var server = new TestServer();
        var table = await server.AddTableAsync(Entry, Prize);
        await server.ClearOffersAsync();
        await server.AddOfferAsync("felt_sale", Currency.Coins, 1000 - Entry + 1, look: LookId.NavyFelt);
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;
        var match = await MeetAsync(alice, bob, table);
        Assert.Equal(HttpStatusCode.NoContent, await TestShop.BuyAsync(server, "bob", "felt_sale"));
        await ProfileAsync(bob);

        await SitDownAsync(alice, bob, match);

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await alice.ReceiveCloseAsync());
        Assert.Equal(WebSocketCloseStatus.InternalServerError, await bob.ReceiveCloseAsync());
        var (aliceAgain, alicesWelcome, alicesProfile) = await server.ReceiveProfileAsync("alice");
        using var _3 = aliceAgain;
        var (bobAgain, bobsWelcome, bobsProfile) = await server.ReceiveProfileAsync("bob");
        using var _4 = bobAgain;
        Assert.Null(alicesWelcome.ActiveMatchId);
        Assert.Null(bobsWelcome.ActiveMatchId);
        Assert.Equal((1000, Entry - 1), (alicesProfile.Coins, bobsProfile.Coins));
        Assert.Equal(LookId.NavyFelt, bobsProfile.Felt);
        await bobAgain.SendAsync(Join(table));
        Assert.Equal(new QueueRefused(QueueRefusalReason.NotEnoughCoins), await bobAgain.ReceiveAsync<QueueRefused>(MessageType.QueueRefused));
    }

    [Fact]
    public async Task JoinThatCannotBeChecked_ClosesTheConnection()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;
        await using var database = server.OpenDatabase();
        await database.Database.ExecuteSqlAsync($"ALTER TABLE tables RENAME TO lost_tables");

        await client.SendAsync(Join(TestServer.FreeTable));

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await client.ReceiveCloseAsync());
    }

    private static async Task<(TestClient Alice, TestClient Bob, Guid Match)> DealAsync(TestServer server, int table)
    {
        var (alice, _) = await server.SignInAsync("alice");
        var (bob, _) = await server.SignInAsync("bob");
        var match = await MeetAsync(alice, bob, table);
        await SitDownAsync(alice, bob, match);
        return (alice, bob, match);
    }

    private static async Task<Guid> MeetAsync(TestClient alice, TestClient bob, int table)
    {
        await alice.SendAsync(Join(table));
        await bob.SendAsync(Join(table));
        await alice.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        return (await bob.ReceiveAsync<MatchFound>(MessageType.MatchFound)).MatchId;
    }

    private static async Task SitDownAsync(TestClient alice, TestClient bob, Guid match)
    {
        var ready = new Envelope(MessageType.TableReady, 2, ProtocolSerializer.Serialize(new TableReady(match)));
        await alice.SendAsync(ready);
        await bob.SendAsync(ready);
    }

    private static async Task<int?> EventOfAsync(TestServer server, Guid match)
    {
        await using var database = server.OpenDatabase();
        return (await database.Matches.SingleAsync(row => row.Id == match)).EventId;
    }

    private static Task<ProfileChanged> ProfileAsync(TestClient client)
    {
        return client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
    }

    private static Envelope Join(int? table, uint requestId = 1)
    {
        return new Envelope(MessageType.QueueJoin, requestId, ProtocolSerializer.Serialize(new QueueJoin(table)));
    }

    private static Envelope Concede(Guid match)
    {
        return new Envelope(MessageType.Concede, 3, ProtocolSerializer.Serialize(new Concede(match)));
    }
}
