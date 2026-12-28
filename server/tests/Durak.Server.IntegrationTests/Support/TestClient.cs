using System.Net.WebSockets;
using Durak.Contracts;

namespace Durak.Server.IntegrationTests.Support;

internal sealed class TestClient(ClientWebSocket socket) : IDisposable
{
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(10);

    private readonly byte[] _buffer = new byte[16 * 1024];

    public Task SendHelloAsync(string idToken, int protocolVersion = ProtocolVersion.Current, uint requestId = 1)
    {
        return SendAsync(new Envelope(MessageType.Hello, requestId, ProtocolSerializer.Serialize(new Hello(protocolVersion, idToken))));
    }

    public Task SendAsync(Envelope envelope)
    {
        return SendAsync(ProtocolSerializer.Serialize(envelope));
    }

    public Task SendAsync(ReadOnlyMemory<byte> bytes, WebSocketMessageType type = WebSocketMessageType.Binary, bool endOfMessage = true)
    {
        return socket.SendAsync(bytes, type, endOfMessage, CancellationToken.None).AsTask();
    }

    public async Task<Envelope> ReceiveAsync()
    {
        var envelope = await TryReceiveAsync();
        Assert.True(envelope is not null, $"The server closed the connection with {socket.CloseStatus}.");
        return envelope;
    }

    public async Task<T> ReceiveAsync<T>(MessageType type)
    {
        Envelope envelope;
        do
        {
            envelope = await ReceiveAsync();
        }
        while (envelope.Type != type);

        return ProtocolSerializer.Deserialize<T>(envelope.Payload);
    }

    public async Task<Envelope?> TryReceiveAsync()
    {
        var length = await ReceiveBytesAsync();
        return socket.CloseStatus is null ? ProtocolSerializer.Deserialize<Envelope>(_buffer.AsSpan(0, length)) : null;
    }

    public async Task<WebSocketCloseStatus?> ReceiveCloseAsync()
    {
        if (socket.CloseStatus is null)
        {
            Assert.Null(await TryReceiveAsync());
        }

        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        return socket.CloseStatus;
    }

    public Task SendCloseAsync()
    {
        return socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
    }

    public async Task<WebSocketCloseStatus?> CloseAsync()
    {
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).WaitAsync(HangGuard);
        return socket.CloseStatus;
    }

    public void Dispose()
    {
        socket.Dispose();
    }

    private async Task<int> ReceiveBytesAsync()
    {
        var length = 0;
        ValueWebSocketReceiveResult received;
        do
        {
            received = await socket.ReceiveAsync(_buffer.AsMemory(length), CancellationToken.None).AsTask().WaitAsync(HangGuard);
            length += received.Count;
        }
        while (!received.EndOfMessage);

        return length;
    }
}
