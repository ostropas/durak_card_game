using System.Diagnostics.CodeAnalysis;
using System.Net.WebSockets;
using System.Threading.RateLimiting;
using Durak.Contracts;
using MessagePack;

namespace Durak.Server;

// Anyone can reach it, and outgoing traffic is billed: the limits are for the whole process and cap that bill.
public sealed class EchoEndpoint(IHostApplicationLifetime lifetime) : IDisposable
{
    public const string ConnectionPolicy = "echo-connections";
    public const int MaxConnections = 20;
    public const int MaxMessagesPerSecond = 20;
    public const int MaxMessageBytes = 1024;

    private readonly TokenBucketRateLimiter _messages = new(new TokenBucketRateLimiterOptions
    {
        TokenLimit = MaxMessagesPerSecond,
        TokensPerPeriod = MaxMessagesPerSecond,
        ReplenishmentPeriod = TimeSpan.FromSeconds(1)
    });

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        await using var stopping = lifetime.ApplicationStopping.Register(() => _ = AnnounceStopAsync(socket));
        try
        {
            await EchoAsync(socket, context.RequestAborted);
        }
        catch (WebSocketException)
        {
            // The connection dropped or the client broke the WebSocket protocol: either way it is over.
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
        }
    }

    public void Dispose() => _messages.Dispose();

    private async Task EchoAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxMessageBytes];
        while (true)
        {
            var length = 0;
            ValueWebSocketReceiveResult received;
            do
            {
                if (length == buffer.Length)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, null, cancellationToken);
                    return;
                }

                received = await socket.ReceiveAsync(buffer.AsMemory(length), cancellationToken);
                length += received.Count;
            }
            while (!received.EndOfMessage);

            if (received.MessageType == WebSocketMessageType.Close)
            {
                if (socket.State == WebSocketState.CloseReceived)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, cancellationToken);
                }

                return;
            }

            using var permit = _messages.AttemptAcquire();
            if (!permit.IsAcquired)
            {
                await socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, null, cancellationToken);
                return;
            }

            if (received.MessageType != WebSocketMessageType.Binary || !TryRead(buffer.AsSpan(0, length), out var envelope))
            {
                await socket.CloseAsync(WebSocketCloseStatus.InvalidPayloadData, null, cancellationToken);
                return;
            }

            await socket.SendAsync(ProtocolSerializer.Serialize(envelope), WebSocketMessageType.Binary, true, cancellationToken);
        }
    }

    private static async Task AnnounceStopAsync(WebSocket socket)
    {
        try
        {
            await socket.CloseOutputAsync(WebSocketCloseStatus.EndpointUnavailable, null, CancellationToken.None);
        }
        catch (Exception exception) when (exception is WebSocketException or ObjectDisposedException)
        {
            // The connection ended on its own first.
        }
    }

    private static bool TryRead(ReadOnlySpan<byte> bytes, [NotNullWhen(true)] out Envelope? envelope)
    {
        try
        {
            envelope = ProtocolSerializer.Deserialize<Envelope>(bytes);
            return true;
        }
        catch (MessagePackSerializationException)
        {
            envelope = null;
            return false;
        }
    }
}
