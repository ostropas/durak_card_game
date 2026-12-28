using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class MatchLog(IDbContextFactory<DurakDbContext> databases) : IMatchLog
{
    public async Task OpenAsync(MatchHeader header, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(header);

        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        database.Matches.Add(new Match
        {
            Id = header.MatchId,
            RulesVersion = DurakGame.RulesVersion,
            Seed = header.Seed,
            StartedAt = header.StartedAt,
            Participants = [.. header.Seats.Select((player, seat) => new MatchParticipant { Seat = seat, PlayerId = player?.Value })],
        });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        database.MatchCommands.Add(new LoggedCommand { MatchId = matchId, Seq = sequence, Seat = seat, Command = command });
        await database.SaveChangesAsync(cancellationToken);
    }
}
