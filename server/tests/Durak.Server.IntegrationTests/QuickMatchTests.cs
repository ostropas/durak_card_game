using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Matches.Tests.Support;
using Durak.Server.IntegrationTests.Support;

namespace Durak.Server.IntegrationTests;

public sealed class QuickMatchTests
{
    private const int Seed = 1;

    private static readonly Envelope QuickMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin()));

    [Fact]
    public async Task Player_PlaysAWholeMatchAgainstABot()
    {
        using var server = new TestServer(("Realtime:MaxMessagesPerSecond", "10000"));
        var (client, _) = await server.SignInAsync("alice");
        using var _1 = client;

        await client.SendAsync(QuickMatch);
        var (match, end) = await new RandomClient(client.ReceiveAsync, envelope => _ = client.SendAsync(envelope), Seed).PlayAsync();

        Assert.Equal([new MatchSeat(IsBot: false), new MatchSeat(IsBot: true)], match.Seats);
        Assert.Equal(MatchPhase.Finished, end.Phase);
    }

    [Fact]
    public async Task Player_ReturnsToTheMatchAfterADisconnect()
    {
        using var server = new TestServer();
        var (lost, first) = await server.ReceiveWelcomeAsync("alice");
        await lost.SendAsync(QuickMatch);
        var before = await ReceiveMatchAsync(lost);
        lost.Dispose();

        var (client, second) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = client;
        await client.SendAsync(QuickMatch);

        Assert.Null(first.ActiveMatchId);
        Assert.Equal(before, second.ActiveMatchId);
        Assert.Equal(before, await ReceiveMatchAsync(client));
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
