using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Matches;
using Durak.Matches.Tests.Support;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Durak.Server.IntegrationTests;

public sealed class QuickMatchTests
{
    private const int Seed = 1;

    private static readonly (string, string) BotAtOnce = ("Matches:BotDelay", "00:00:00");

    private static readonly (string, string) DealtOnlyToSeatedPlayers = ("Matches:SeatingTime", "01:00:00");

    private static readonly Envelope QuickMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TestServer.FreeTable)));

    private static readonly Envelope Tutorial = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TestServer.FreeTable, WantsTutorial: true)));

    private static readonly Envelope ReturnToTheMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TableId: null)));

    [Fact]
    public async Task Player_PlaysAWholeMatchAgainstABot()
    {
        using var server = new TestServer(
            BotAtOnce,
            DealtOnlyToSeatedPlayers,
            ("Matches:MinBotThinkTime", "00:00:00"),
            ("Matches:MaxBotThinkTime", "00:00:00"),
            ("Matches:TakeBackTime", "00:00:00"),
            ("Realtime:MaxMessagesPerSecond", "10000"));
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(QuickMatch);
        var player = new RandomClient(client.ReceiveAsync, envelope => _ = client.SendAsync(envelope), Seed);
        var (match, end) = await player.PlayAsync();

        Assert.Equal([false, true], match.Seats.Select(seat => seat.IsBot));
        Assert.Equal(MatchPhase.Finished, end.Phase);
        var (ratingDelta, prize) = end.Loser is null ? (0, 0) : end.Loser == end.Seat ? (-16, 0) : (16, 50);
        Assert.Equal(new MatchEnded(match.MatchId, ratingDelta, prize), await client.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        var profile = await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        Assert.Equal((1000 + prize - (player.TakeBacks * MatchHost.TakeBackPrice), 1000 + ratingDelta, 1 + player.TakeBacks), (profile.Coins, profile.Rating, profile.Version));
    }

    [Fact]
    public async Task Newcomer_PlaysTheTutorialAndIsANewcomerNoMore()
    {
        using var server = new TestServer(
            ("Matches:TutorialBotDelay", "00:00:00"),
            DealtOnlyToSeatedPlayers,
            ("Matches:MinBotThinkTime", "00:00:00"),
            ("Matches:MaxBotThinkTime", "00:00:00"),
            ("Realtime:MaxMessagesPerSecond", "10000"));
        var (client, before) = await server.ReceiveWelcomeAsync("alice");

        await client.SendAsync(Tutorial);
        var (match, end) = await new RandomClient(client.ReceiveAsync, envelope => _ = client.SendAsync(envelope), Seed).PlayAsync();
        var ended = await client.ReceiveAsync<MatchEnded>(MessageType.MatchEnded);
        client.Dispose();
        var (later, afterwards) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = later;

        Assert.True(match.IsTutorial);
        Assert.Equal(end.Loser == end.Seat ? (-16, 0) : (16, 50), (ended.RatingDelta, ended.Prize));
        Assert.Equal((true, false), (before.IsNewcomer, afterwards.IsNewcomer));
    }

    [Fact]
    public async Task NewcomerWhoBreaksTheTutorialOff_IsStillANewcomer()
    {
        using var server = new TestServer(("Matches:TutorialBotDelay", "00:00:00"));
        var (table, _) = await server.SignInAsync("alice");
        await table.SendAsync(Tutorial);
        var brokenOff = await table.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        await table.SendAsync(new Envelope(MessageType.TableReady, 2, ProtocolSerializer.Serialize(new TableReady(brokenOff.MatchId))));
        await table.ReceiveAsync<MatchSnapshot>(MessageType.MatchSnapshot);
        table.Dispose();

        var (client, welcome) = await server.ReceiveWelcomeAsync("alice");
        await client.SendAsync(Tutorial);
        var next = await client.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        client.Dispose();
        var (later, afterwards) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = later;

        Assert.Equal((brokenOff.MatchId, true, true), (welcome.ActiveMatchId, welcome.IsTutorialActive, welcome.IsNewcomer));
        Assert.NotEqual(brokenOff.MatchId, next.MatchId);
        Assert.True(next.IsTutorial);
        Assert.True(afterwards.IsNewcomer);
        await using var database = server.OpenDatabase();
        Assert.NotNull((await database.Matches.SingleAsync(row => row.Id == brokenOff.MatchId)).EndedAt);
    }

    [Fact]
    public async Task Player_ReturnsToTheMatchAfterADisconnect()
    {
        using var server = new TestServer(BotAtOnce);
        var (lost, first) = await server.ReceiveWelcomeAsync("alice");
        await lost.SendAsync(QuickMatch);
        var before = await ReceiveMatchAsync(lost);
        lost.Dispose();

        var (client, second) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = client;
        await client.SendAsync(ReturnToTheMatch);

        Assert.Null(first.ActiveMatchId);
        Assert.Equal(before, second.ActiveMatchId);
        Assert.Equal(before, await ReceiveMatchAsync(client));
    }

    [Fact]
    public async Task TwoPlayers_PlayAWholeMatchAgainstEachOther()
    {
        using var server = new TestServer(DealtOnlyToSeatedPlayers, ("Realtime:MaxMessagesPerSecond", "10000"));
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;

        await alice.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        var ends = await Task.WhenAll(
            new RandomClient(alice.ReceiveAsync, envelope => _ = alice.SendAsync(envelope), Seed).PlayAsync(),
            new RandomClient(bob.ReceiveAsync, envelope => _ = bob.SendAsync(envelope), ~Seed).PlayAsync());

        Assert.Equal(ends[0].Match.MatchId, ends[1].Match.MatchId);
        Assert.Equal(ends[0].End.Loser, ends[1].End.Loser);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlayerWhoStopsLooking_IsNotSeated(bool byDisconnecting)
    {
        using var server = new TestServer();
        var (alice, _) = await server.SignInAsync("alice");
        await alice.SendAsync(QuickMatch);
        if (byDisconnecting)
        {
            await alice.CloseAsync();
        }
        else
        {
            await alice.SendAsync(new Envelope(MessageType.QueueLeave, 2, ProtocolSerializer.Serialize(new QueueLeave())));
            await alice.SendAsync(new Envelope(MessageType.Ping, 3, []));
            Assert.Equal(MessageType.Pong, (await alice.ReceiveAsync()).Type);
        }

        var (bob, _) = await server.SignInAsync("bob");
        using var _1 = bob;
        await bob.SendAsync(QuickMatch);
        var found = bob.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        while (!found.IsCompleted)
        {
            server.Time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(10);
        }

        Assert.Contains(new MatchSeat(IsBot: true), (await found).Seats);
        alice.Dispose();
    }

    [Theory]
    [InlineData(true, SeatStatus.Disconnected)]
    [InlineData(false, SeatStatus.PlayedByBot)]
    public async Task PlayerWhoGoesAndComesBack_IsShownToTheOpponent(bool byDisconnecting, SeatStatus absent)
    {
        using var server = new TestServer();
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;
        await alice.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        var match = await ReceiveMatchAsync(alice);

        if (byDisconnecting)
        {
            await alice.CloseAsync();
        }
        else
        {
            await alice.SendAsync(new Envelope(MessageType.QueueLeave, 2, ProtocolSerializer.Serialize(new QueueLeave())));
        }

        Assert.Equal(absent, await ReceiveStatusAsync(bob));

        var (returned, welcome) = await server.ReceiveWelcomeAsync("alice");
        using var _3 = returned;
        await returned.SendAsync(ReturnToTheMatch);

        Assert.Equal(match, welcome.ActiveMatchId);
        Assert.Equal(SeatStatus.Connected, await ReceiveStatusAsync(bob));
    }

    [Fact]
    public async Task PlayerWhoReconnectsWithoutAskingForTheMatch_IsStillAbsent()
    {
        using var server = new TestServer();
        var (alice, _) = await server.SignInAsync("alice");
        using var _1 = alice;
        var (bob, _) = await server.SignInAsync("bob");
        using var _2 = bob;
        await alice.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        await ReceiveMatchAsync(alice);

        var (menu, _) = await server.SignInAsync("alice");
        using var _3 = menu;
        await alice.CloseAsync();

        Assert.Equal(SeatStatus.Disconnected, await ReceiveStatusAsync(bob));
    }

    [Fact]
    public async Task PlayerWhoConcedesWithoutReturningToTheTable_LosesTheMatchAndHasNoneLeft()
    {
        using var server = new TestServer();
        var (table, _) = await server.SignInAsync("alice");
        var (bob, _) = await server.SignInAsync("bob");
        using var _1 = bob;
        await table.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        var match = await ReceiveMatchAsync(table);
        table.Dispose();
        var (menu, welcome) = await server.ReceiveWelcomeAsync("alice");

        await menu.SendAsync(new Envelope(MessageType.Concede, 2, ProtocolSerializer.Serialize(new Concede(Guid.NewGuid()))));
        await menu.SendAsync(new Envelope(MessageType.Concede, 3, ProtocolSerializer.Serialize(new Concede(match))));
        var end = await ReceiveUpdateAsync(bob);
        menu.Dispose();
        var (later, afterwards) = await server.ReceiveWelcomeAsync("alice");
        using var _2 = later;

        Assert.Equal(match, welcome.ActiveMatchId);
        Assert.Equal([MatchEventKind.Conceded, MatchEventKind.GameEnded], end.Events.Select(played => played.Kind));
        Assert.Equal(MatchPhase.Finished, end.View.Phase);
        Assert.Equal(1 - end.View.Seat, end.View.Loser);
        Assert.Null(afterwards.ActiveMatchId);
    }

    [Theory]
    [InlineData(MessageType.Attack, new byte[] { 0xC0 })]
    [InlineData(MessageType.QueueJoin, new byte[0])]
    public async Task MalformedMessage_ClosesTheConnection(MessageType type, byte[] payload)
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(new Envelope(type, 1, payload));

        Assert.Equal(WebSocketCloseStatus.InvalidPayloadData, await client.ReceiveCloseAsync());
    }

    private static async Task<SeatStatus> ReceiveStatusAsync(TestClient client)
    {
        Envelope changed;
        do
        {
            changed = await client.ReceiveAsync();
        }
        while (changed.Type != MessageType.SeatStatusChanged);

        return ProtocolSerializer.Deserialize<SeatStatusChanged>(changed.Payload).Status;
    }

    private static async Task<MatchUpdate> ReceiveUpdateAsync(TestClient client)
    {
        Envelope update;
        do
        {
            update = await client.ReceiveAsync();
        }
        while (update.Type != MessageType.MatchUpdate);

        return ProtocolSerializer.Deserialize<MatchUpdate>(update.Payload);
    }

    private static async Task<Guid> ReceiveMatchAsync(TestClient client)
    {
        Envelope found;
        do
        {
            // A match message sent before the player asked for the match may come first.
            found = await client.ReceiveAsync();
        }
        while (found.Type != MessageType.MatchFound);

        return ProtocolSerializer.Deserialize<MatchFound>(found.Payload).MatchId;
    }
}
