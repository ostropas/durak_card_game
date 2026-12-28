using System.Threading.Channels;

namespace Durak.Matches.Tests.Support;

internal sealed class StubMatchResults : IMatchResults
{
    private readonly Channel<(MatchResult Result, byte[] Seed)> _recorded = Channel.CreateUnbounded<(MatchResult, byte[])>();

    public Task RecordAsync(MatchResult result, byte[] seed)
    {
        _recorded.Writer.TryWrite((result, seed));
        return Task.CompletedTask;
    }

    public Task<(MatchResult Result, byte[] Seed)> NextAsync()
    {
        return _recorded.Reader.ReadAsync().AsTask().WaitAsync(Inboxes.HangGuard);
    }
}
