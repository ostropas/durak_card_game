using System.Collections.Concurrent;
using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class StubMatchLogs : IMatchLog
{
    private readonly ConcurrentDictionary<Guid, MemoryMatchLog> _logs = new();

    public MemoryMatchLog Of(Guid matchId)
    {
        return _logs.GetOrAdd(matchId, static _ => new MemoryMatchLog());
    }

    public Task<IReadOnlyList<ChangedProfile>> OpenAsync(MatchHeader header, CancellationToken cancellationToken)
    {
        return Of(header.MatchId).OpenAsync(header, cancellationToken);
    }

    public Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken)
    {
        return Of(matchId).AppendAsync(matchId, sequence, seat, command, cancellationToken);
    }

    public Task<PlayerProfile?> TryAppendTakeBackAsync(Guid matchId, int sequence, int seat, PlayerId payer, long price, CancellationToken cancellationToken)
    {
        return Of(matchId).TryAppendTakeBackAsync(matchId, sequence, seat, payer, price, cancellationToken);
    }

    public async Task<StoredMatch?> FindUnfinishedAsync(PlayerId player, CancellationToken cancellationToken)
    {
        var found = await Task.WhenAll(_logs.Values.Select(log => log.FindUnfinishedAsync(player, cancellationToken)));
        return found.FirstOrDefault(match => match is not null);
    }

    public Task<bool> TryTakeOverAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        return Of(matchId).TryTakeOverAsync(matchId, sequence, cancellationToken);
    }

    public Task<IReadOnlyList<ChangedProfile>?> TryVoidAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        return Of(matchId).TryVoidAsync(matchId, sequence, cancellationToken);
    }
}
