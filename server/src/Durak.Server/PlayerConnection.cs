using System.Net.WebSockets;
using System.Threading.Channels;
using System.Threading.RateLimiting;
using Durak.Contracts;
using MessagePack;

namespace Durak.Server;

internal sealed class PlayerConnection : IDisposable
{
    private const int NotClosing = 0;

    private readonly WebSocket _socket;
    private readonly TimeProvider _time;
    private readonly CancellationToken _aborted;
    private readonly Channel<Envelope> _outgoing;
    private readonly TokenBucketRateLimiter _incoming;
    private readonly byte[] _buffer;

    private int _closeStatus = NotClosing;

    public PlayerConnection(WebSocket socket, RealtimeOptions options, TimeProvider time, CancellationToken aborted)
    {
        _socket = socket;
        _time = time;
        _aborted = aborted;
        _outgoing = Channel.CreateBounded<Envelope>(new BoundedChannelOptions(options.MaxQueuedMessages) { SingleReader = true });
        _incoming = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = options.MaxMessagesPerSecond,
            TokensPerPeriod = options.MaxMessagesPerSecond,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
        });
        _buffer = new byte[options.MaxMessageBytes];
    }

    private bool IsClosing => Volatile.Read(ref _closeStatus) != NotClosing;

    public void Dispose()
    {
        _incoming.Dispose();
    }

    public void Send(Envelope envelope)
    {
        if (!_outgoing.Writer.TryWrite(envelope) && !IsClosing)
        {
            // The client reads slower than the game goes on. It reconnects and takes a snapshot.
            _socket.Abort();
        }
    }

    public void Close(WebSocketCloseStatus status)
    {
        if (Interlocked.CompareExchange(ref _closeStatus, (int)status, NotClosing) == NotClosing)
        {
            _outgoing.Writer.Complete();
        }
    }

    public async Task WriteAsync()
    {
        try
        {
            await foreach (var envelope in _outgoing.Reader.ReadAllAsync(CancellationToken.None))
            {
                await _socket.SendAsync(ProtocolSerializer.Serialize(envelope), WebSocketMessageType.Binary, true, CancellationToken.None);
            }

            await _socket.CloseOutputAsync((WebSocketCloseStatus)_closeStatus, null, CancellationToken.None);
        }
        catch (Exception exception) when (IsConnectionLoss(exception))
        {
        }
    }

    public async Task<Envelope?> ReceiveAsync(TimeSpan limit)
    {
        using var timeout = new CancellationTokenSource(limit, _time);
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, _aborted);
        try
        {
            return await ReadEnvelopeAsync(ended.Token);
        }
        catch (Exception exception) when (IsConnectionLoss(exception))
        {
            return null;
        }
    }

    private static bool IsConnectionLoss(Exception exception)
    {
        return exception is WebSocketException or OperationCanceledException;
    }

    private async Task<Envelope?> ReadEnvelopeAsync(CancellationToken cancellationToken)
    {
        var length = 0;
        while (true)
        {
            var received = await _socket.ReceiveAsync(_buffer.AsMemory(length), cancellationToken);
            if (received.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            if (IsClosing)
            {
                length = 0;
                continue;
            }

            length += received.Count;
            if (!received.EndOfMessage)
            {
                if (length == _buffer.Length)
                {
                    Close(WebSocketCloseStatus.MessageTooBig);
                }

                continue;
            }

            if (Read(received.MessageType, length) is { } envelope)
            {
                return envelope;
            }
        }
    }

    private Envelope? Read(WebSocketMessageType type, int length)
    {
        using var permit = _incoming.AttemptAcquire();
        if (!permit.IsAcquired)
        {
            Close(WebSocketCloseStatus.PolicyViolation);
            return null;
        }

        if (type != WebSocketMessageType.Binary)
        {
            Close(WebSocketCloseStatus.InvalidMessageType);
            return null;
        }

        try
        {
            return ProtocolSerializer.Deserialize<Envelope>(_buffer.AsSpan(0, length));
        }
        catch (MessagePackSerializationException)
        {
            Close(WebSocketCloseStatus.InvalidPayloadData);
            return null;
        }
    }
}
