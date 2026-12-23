using System.Diagnostics;
using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Server.IntegrationTests.Support;

namespace Durak.Server.IntegrationTests;

public sealed class PlayerConnectionTests
{
    private const int MaxMessageBytes = 8 * 1024;
    private const int MaxMessagesPerSecond = 20;

    private static readonly byte[] Ping = ProtocolSerializer.Serialize(new Envelope(MessageType.Ping, 7, []));

    [Fact]
    public async Task Ping_IsAnsweredWithItsRequestId()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(Ping.AsMemory(0, 2), endOfMessage: false);
        await client.SendAsync(Ping.AsMemory(2));

        await AssertPongAsync(client);
    }

    [Fact]
    public async Task NewConnection_ReplacesThePlayersEarlierOne()
    {
        using var server = new TestServer();
        var (phone, playerId) = await server.SignInAsync("alice");
        var (tablet, _) = await server.SignInAsync("alice");
        using var _1 = phone;
        using var _2 = tablet;

        Assert.Equal(MessageType.SessionReplaced, (await phone.ReceiveAsync()).Type);
        Assert.Equal(WebSocketCloseStatus.NormalClosure, await phone.ReceiveCloseAsync());

        await tablet.SendAsync(Ping);
        await AssertPongAsync(tablet);
        server.Messenger.Send(new PlayerId(playerId), new Envelope(MessageType.MatchUpdate, 0, [5]));
        Assert.Equal(MessageType.MatchUpdate, (await tablet.ReceiveAsync()).Type);
    }

    [Fact]
    public async Task Messenger_ReachesOnlyTheNamedPlayer()
    {
        using var server = new TestServer();
        var (alice, aliceId) = await server.SignInAsync("alice");
        var (bob, bobId) = await server.SignInAsync("bob");
        using var _1 = alice;
        using var _2 = bob;

        server.Messenger.Send(new PlayerId(aliceId), new Envelope(MessageType.MatchUpdate, 0, [1]));
        server.Messenger.Send(new PlayerId(bobId), new Envelope(MessageType.MatchUpdate, 0, [2]));
        server.Messenger.Send(new PlayerId(Guid.NewGuid()), new Envelope(MessageType.MatchUpdate, 0, [3]));

        Assert.Equal([1], (await alice.ReceiveAsync()).Payload);
        Assert.Equal([2], (await bob.ReceiveAsync()).Payload);
    }

    [Fact]
    public async Task ClientThatDoesNotRead_IsDroppedWithoutBlockingTheSender()
    {
        using var server = new TestServer();
        var (client, playerId) = await server.SignInAsync("alice");
        using var _1 = client;
        var update = new Envelope(MessageType.MatchUpdate, 0, new byte[MaxMessageBytes]);

        for (var i = 0; i < 5_000; i++)
        {
            server.Messenger.Send(new PlayerId(playerId), update);
        }

        await Assert.ThrowsAsync<WebSocketException>(async () =>
        {
            while (true)
            {
                await client.ReceiveAsync();
            }
        });
    }

    [Fact]
    public async Task SilentClient_IsDropped()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await AssertDroppedAsTimePassesAsync(server, client);
    }

    [Fact]
    public async Task ClientThatIgnoresTheClose_IsDropped()
    {
        using var server = new TestServer();
        using var client = await SignInWithUnreadMessagesAsync(server);

        await client.SendAsync(new Envelope(MessageType.Welcome, 0, []));

        await AssertRequestEndsAsTimePassesAsync(server);
    }

    [Fact]
    public async Task ClientThatClosesWithoutReading_IsDropped()
    {
        using var server = new TestServer();
        using var client = await SignInWithUnreadMessagesAsync(server);

        await client.SendCloseAsync();

        await AssertRequestEndsAsTimePassesAsync(server);
    }

    [Fact]
    public async Task ClientThatNeverSaysHello_IsDropped()
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();

        await AssertDroppedAsTimePassesAsync(server, client);
    }

    [Fact]
    public async Task ClientThatPings_StaysConnected()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        for (var i = 0; i < 4; i++)
        {
            await client.SendAsync(Ping);
            await AssertPongAsync(client);
            server.Time.Advance(TimeSpan.FromSeconds(10));
        }

        await client.SendAsync(Ping);
        await AssertPongAsync(client);
    }

    [Theory]
    [InlineData(MaxMessageBytes, WebSocketCloseStatus.InvalidPayloadData)]
    [InlineData(MaxMessageBytes + 1, WebSocketCloseStatus.MessageTooBig)]
    [InlineData(20 * MaxMessageBytes, WebSocketCloseStatus.MessageTooBig)]
    public async Task MessageSize_IsLimited(int bytes, WebSocketCloseStatus expected)
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(new byte[bytes]);

        Assert.Equal(expected, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task ClientOverTheMessageRate_IsClosed()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        for (var i = 0; i < 10 * MaxMessagesPerSecond; i++)
        {
            await client.SendAsync(Ping);
        }

        var status = default(WebSocketCloseStatus?);
        var answered = 0;
        while (status is null)
        {
            (status, answered) = await client.TryReceiveAsync() is null ? (await client.ReceiveCloseAsync(), answered) : (null, answered + 1);
        }

        Assert.Equal(WebSocketCloseStatus.PolicyViolation, status);
        Assert.InRange(answered, MaxMessagesPerSecond - 1, 5 * MaxMessagesPerSecond);
    }

    [Fact]
    public async Task MessageThatDoesNotBelongHere_ClosesTheConnection()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendHelloAsync(server.Tokens.Issue("alice"));

        Assert.Equal(WebSocketCloseStatus.InvalidPayloadData, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task TextMessage_ClosesTheConnection()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync("hi"u8.ToArray(), WebSocketMessageType.Text);

        Assert.Equal(WebSocketCloseStatus.InvalidMessageType, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task ClientsClose_IsAnswered()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        Assert.Equal(WebSocketCloseStatus.NormalClosure, await client.CloseAsync());
    }

    [Fact]
    public async Task StoppingServer_TellsTheClient()
    {
        using var server = new TestServer();
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        server.Stop();

        Assert.Equal(WebSocketCloseStatus.EndpointUnavailable, await client.ReceiveCloseAsync());
    }

    private static async Task AssertPongAsync(TestClient client)
    {
        var pong = await client.ReceiveAsync();
        Assert.Equal(MessageType.Pong, pong.Type);
        Assert.Equal(7u, pong.RequestId);
    }

    private static async Task<TestClient> SignInWithUnreadMessagesAsync(TestServer server)
    {
        var (client, playerId) = await server.SignInAsync("alice");
        for (var i = 0; i < 32; i++)
        {
            server.Messenger.Send(new PlayerId(playerId), new Envelope(MessageType.MatchUpdate, 0, new byte[1024 * 1024]));
        }

        return client;
    }

    private static async Task AssertRequestEndsAsTimePassesAsync(TestServer server)
    {
        var waiting = Stopwatch.StartNew();
        while (server.HasOpenRequests)
        {
            Assert.True(waiting.Elapsed < TimeSpan.FromSeconds(10), "The server still holds the connection.");
            server.Time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1);
        }
    }

    private static async Task AssertDroppedAsTimePassesAsync(TestServer server, TestClient client)
    {
        var dropped = client.ReceiveAsync();
        while (!dropped.IsCompleted)
        {
            server.Time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1);
        }

        await Assert.ThrowsAsync<WebSocketException>(() => dropped);
    }
}
