using System.Threading.Channels;

namespace Durak.Matches.Tests.Support;

internal sealed class StubMatchResults : IMatchResults
{
    private readonly Channel<MatchResult> _recorded = Channel.CreateUnbounded<MatchResult>();

    public bool IsEmpty => _recorded.Reader.Count == 0;

    public Task RecordAsync(MatchResult result)
    {
        _recorded.Writer.TryWrite(result);
        return Task.CompletedTask;
    }

    public Task<MatchResult> NextAsync()
    {
        return _recorded.Reader.ReadAsync().AsTask().WaitAsync(Inboxes.HangGuard);
    }
}
