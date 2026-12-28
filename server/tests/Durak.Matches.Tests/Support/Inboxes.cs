using System.Collections.Concurrent;
using System.Threading.Channels;
using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class Inboxes : IPlayerMessenger
{
    public static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<PlayerId, Channel<Envelope>> _inboxes = new();
    private readonly Channel<PlayerId> _disconnected = Channel.CreateUnbounded<PlayerId>();
    private bool _fails;

    public event Action<PlayerId, Envelope>? Sending;

    public void FailNextSend()
    {
        _fails = true;
    }

    public void Send(PlayerId player, Envelope envelope)
    {
        if (_fails)
        {
            _fails = false;
            throw new IOException();
        }

        Sending?.Invoke(player, envelope);
        Inbox(player).Writer.TryWrite(envelope);
    }

    public void Disconnect(PlayerId player)
    {
        _disconnected.Writer.TryWrite(player);
    }

    public Task<PlayerId> NextDisconnectedAsync()
    {
        return _disconnected.Reader.ReadAsync().AsTask().WaitAsync(HangGuard);
    }

    public async Task<Envelope> NextAsync(PlayerId player)
    {
        return await Inbox(player).Reader.ReadAsync().AsTask().WaitAsync(HangGuard);
    }

    public bool IsEmpty(PlayerId player)
    {
        return Inbox(player).Reader.Count == 0;
    }

    private Channel<Envelope> Inbox(PlayerId player)
    {
        return _inboxes.GetOrAdd(player, static _ => Channel.CreateUnbounded<Envelope>());
    }
}
