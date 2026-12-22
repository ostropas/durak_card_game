using System.Net;
using System.Net.WebSockets;
using Durak.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Durak.Server.IntegrationTests;

public sealed class EchoEndpointTests : IDisposable
{
    private static readonly byte[] Frame = ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 7, [1, 2, 3]));

    // One server per test: its limits count for the whole process.
    private readonly WebApplicationFactory<Program> _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Echo_ReturnsEveryEnvelope()
    {
        using var socket = await ConnectAsync();

        await SendAsync(socket, Frame);
        await SendAsync(socket, ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 8, [4])));

        Assert.Equal(7u, (await ReceiveEnvelopeAsync(socket)).RequestId);
        var second = await ReceiveEnvelopeAsync(socket);
        Assert.Equal(8u, second.RequestId);
        Assert.Equal([4], second.Payload);
    }

    [Fact]
    public async Task Echo_JoinsAMessageSentInParts()
    {
        using var socket = await ConnectAsync();

        await socket.SendAsync(Frame.AsMemory(0, 2), WebSocketMessageType.Binary, false, CancellationToken.None);
        await SendAsync(socket, Frame.AsMemory(2));

        Assert.Equal([1, 2, 3], (await ReceiveEnvelopeAsync(socket)).Payload);
    }

    [Fact]
    public async Task Echo_AcceptsAMessageOfExactlyTheLimit()
    {
        using var socket = await ConnectAsync();
        var overhead = ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 7, new byte[512])).Length - 512;
        var frame = ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 7, new byte[EchoEndpoint.MaxMessageBytes - overhead]));
        Assert.Equal(EchoEndpoint.MaxMessageBytes, frame.Length);

        await SendAsync(socket, frame);

        Assert.Equal(7u, (await ReceiveEnvelopeAsync(socket)).RequestId);
    }

    [Fact]
    public async Task Echo_ClosesOnAMessageOverTheLimit()
    {
        using var socket = await ConnectAsync();

        await SendAsync(socket, new byte[EchoEndpoint.MaxMessageBytes + 1]);

        Assert.Equal(WebSocketCloseStatus.MessageTooBig, await ReceiveCloseAsync(socket));
    }

    [Theory]
    [InlineData(WebSocketMessageType.Binary, new byte[] { 0xC0 })]
    [InlineData(WebSocketMessageType.Text, new byte[] { 0x68, 0x69 })]
    public async Task Echo_ClosesOnAMessageThatIsNotAnEnvelope(WebSocketMessageType type, byte[] bytes)
    {
        using var socket = await ConnectAsync();

        await socket.SendAsync(bytes, type, true, CancellationToken.None);

        Assert.Equal(WebSocketCloseStatus.InvalidPayloadData, await ReceiveCloseAsync(socket));
    }

    [Fact]
    public async Task Echo_ClosesAClientOverTheMessageRate()
    {
        using var socket = await ConnectAsync();
        var buffer = new byte[EchoEndpoint.MaxMessageBytes];
        var echoed = 0;

        while (echoed < 50 * EchoEndpoint.MaxMessagesPerSecond)
        {
            await SendAsync(socket, Frame);
            if ((await socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None)).MessageType == WebSocketMessageType.Close)
            {
                break;
            }

            echoed++;
        }

        Assert.Equal(WebSocketCloseStatus.PolicyViolation, socket.CloseStatus);
        Assert.True(echoed >= EchoEndpoint.MaxMessagesPerSecond);
    }

    [Fact]
    public async Task Echo_RefusesAConnectionOverTheLimit()
    {
        var sockets = new List<WebSocket>();
        for (var i = 0; i < EchoEndpoint.MaxConnections; i++)
        {
            sockets.Add(await ConnectAsync());
        }

        await Assert.ThrowsAnyAsync<InvalidOperationException>(ConnectAsync);

        foreach (var socket in sockets)
        {
            socket.Dispose();
        }
    }

    [Fact]
    public async Task Echo_TellsTheClientThatTheServerStops()
    {
        using var socket = await ConnectAsync();
        await SendAsync(socket, Frame);
        await ReceiveEnvelopeAsync(socket);

        _factory.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        Assert.Equal(WebSocketCloseStatus.EndpointUnavailable, await ReceiveCloseAsync(socket));
    }

    [Fact]
    public async Task Echo_AnswersTheClientsClose()
    {
        using var socket = await ConnectAsync();

        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);

        Assert.Equal(WebSocketCloseStatus.NormalClosure, socket.CloseStatus);
    }

    [Fact]
    public async Task Echo_RejectsAPlainRequest()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/ws", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private Task<WebSocket> ConnectAsync() =>
        _factory.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/ws"), CancellationToken.None);

    private static ValueTask SendAsync(WebSocket socket, ReadOnlyMemory<byte> bytes) =>
        socket.SendAsync(bytes, WebSocketMessageType.Binary, true, CancellationToken.None);

    private static async Task<Envelope> ReceiveEnvelopeAsync(WebSocket socket)
    {
        var buffer = new byte[EchoEndpoint.MaxMessageBytes];
        var received = await socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
        Assert.True(received.EndOfMessage);
        return ProtocolSerializer.Deserialize<Envelope>(buffer.AsSpan(0, received.Count));
    }

    private static async Task<WebSocketCloseStatus?> ReceiveCloseAsync(WebSocket socket)
    {
        var received = await socket.ReceiveAsync(new byte[16].AsMemory(), CancellationToken.None);
        Assert.Equal(WebSocketMessageType.Close, received.MessageType);
        return socket.CloseStatus;
    }
}
