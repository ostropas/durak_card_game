using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class MatchLog(IDbContextFactory<DurakDbContext> databases, TimeProvider time) : IMatchLog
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
        Append(database, matchId, sequence, seat, command);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<PlayerProfile?> TryAppendTakeBackAsync(Guid matchId, int sequence, int seat, PlayerId payer, long price, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var player = (await database.LockPlayersAsync([payer.Value], cancellationToken))[payer.Value];
        if (player.Wallet.Coins < price)
        {
            return null;
        }

        player.Version++;
        player.Wallet.Coins -= price;
        database.RewardGrants.Add(new RewardGrant
        {
            SourceType = GrantSource.TakeBack,
            SourceId = $"{matchId}/{sequence}",
            PlayerId = player.Id,
            Coins = -price,
            GrantedAt = time.GetUtcNow(),
        });
        Append(database, matchId, sequence, seat, new GameCommand.TakeBack());
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PlayerProfile(player.Nickname, player.Wallet.Coins, player.Stats.Rating, player.Version);
    }

    public async Task<StoredMatch?> FindUnfinishedAsync(PlayerId player, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var match = await database.Matches
            .AsNoTracking()
            .Include(row => row.Participants.OrderBy(participant => participant.Seat))
            .Where(row => row.EndedAt == null && row.Participants.Any(participant => participant.PlayerId == player.Value))
            .OrderByDescending(row => row.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (match is null)
        {
            return null;
        }

        var log = await database.MatchCommands.AsNoTracking().Where(row => row.MatchId == match.Id).OrderBy(row => row.Seq).ToListAsync(cancellationToken);
        Guid?[] players = [.. match.Participants.Select(participant => participant.PlayerId)];
        Guid[] humans = [.. players.OfType<Guid>()];
        var isSuperseded = await database.Matches.AnyAsync(
            row => row.StartedAt > match.StartedAt && row.Participants.Any(participant => participant.PlayerId != null && humans.Contains(participant.PlayerId.Value)),
            cancellationToken);
        return new StoredMatch(
            new MatchHeader(match.Id, match.Seed, match.StartedAt, [.. players.Select(id => id is { } human ? new PlayerId(human) : (PlayerId?)null)]),
            match.RulesVersion,
            log.Count,
            [.. from row in log where row.Seat != null select new StoredMove(row.Seat!.Value, CommandText.TryRead(row.Command!))],
            isSuperseded);
    }

    public async Task<bool> TryTakeOverAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await TryTakeOverAsync(database, matchId, sequence, cancellationToken);
    }

    public async Task<bool> TryVoidAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        // The takeover stops a process that may still play the match.
        if (!await TryTakeOverAsync(database, matchId, sequence, cancellationToken))
        {
            return false;
        }

        var ended = await database.Matches
            .Where(row => row.Id == matchId && row.EndedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.EndedAt, time.GetUtcNow()), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ended > 0;
    }

    private static void Append(DurakDbContext database, Guid matchId, int sequence, int seat, GameCommand command)
    {
        database.MatchCommands.Add(new LoggedCommand { MatchId = matchId, Seq = sequence, Seat = seat, Command = CommandText.Write(command) });
    }

    private static async Task<bool> TryTakeOverAsync(DurakDbContext database, Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        database.MatchCommands.Add(new LoggedCommand { MatchId = matchId, Seq = sequence, Seat = null, Command = null });
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return false;
        }
    }
}
