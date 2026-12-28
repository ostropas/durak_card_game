using Durak.Domain;

namespace Durak.Matches;

public interface IMatchLog
{
    Task OpenAsync(MatchHeader header, CancellationToken cancellationToken);

    Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken);
}
