using Durak.Domain;

namespace Durak.Matches;

public interface IMatchLog
{
    Task<IReadOnlyList<ChangedProfile>> OpenAsync(MatchHeader header, CancellationToken cancellationToken);

    Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken);

    Task<PlayerProfile?> TryAppendTakeBackAsync(Guid matchId, int sequence, int seat, PlayerId payer, long price, CancellationToken cancellationToken);

    Task<StoredMatch?> FindUnfinishedAsync(PlayerId player, CancellationToken cancellationToken);

    Task<bool> TryTakeOverAsync(Guid matchId, int sequence, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChangedProfile>?> TryVoidAsync(Guid matchId, int sequence, CancellationToken cancellationToken);
}
