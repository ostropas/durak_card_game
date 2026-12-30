using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class MatchLog(IDbContextFactory<DurakDbContext> databases, TimeProvider time) : IMatchLog
{
    public async Task<IReadOnlyList<ChangedProfile>> OpenAsync(MatchHeader header, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(header);

        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var table = await database.Tables.SingleAsync(row => row.Id == header.Table.Id, cancellationToken);
        var running = await database.EventsRunningAt(header.StartedAt).SingleOrDefaultAsync(row => row.TableId == table.Id, cancellationToken);
        var charged = await ChargeEntriesAsync(database, header, table.Entry, cancellationToken);
        database.Matches.Add(new Match
        {
            Id = header.MatchId,
            RulesVersion = DurakGame.RulesVersion,
            Seed = header.Seed,
            StartedAt = header.StartedAt,
            Table = table,
            EventId = running?.Id,
            Entry = table.Entry,
            Prize = table.PrizeDuring(running),
            Participants = [.. header.Seats.Select((player, seat) => new MatchParticipant { Seat = seat, PlayerId = player?.Value })],
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return charged;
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
        database.Grant(player, GrantSource.TakeBack, $"{matchId}/{sequence}", time.GetUtcNow(), -price);
        Append(database, matchId, sequence, seat, new GameCommand.TakeBack());
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return player.ToProfile();
    }

    public async Task<StoredMatch?> FindUnfinishedAsync(PlayerId player, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var match = await database.Matches
            .AsNoTracking()
            .Include(row => row.Participants.OrderBy(participant => participant.Seat))
            .Include(row => row.Table)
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
        var profiles = await database.Players
            .Where(row => humans.Contains(row.Id))
            .ToDictionaryAsync(row => new PlayerId(row.Id), row => new PublicProfile(row.Nickname, row.Avatar), cancellationToken);
        return new StoredMatch(
            new MatchHeader(match.Id, match.Seed, match.StartedAt, [.. players.Select(id => id is { } human ? new PlayerId(human) : (PlayerId?)null)], match.Table.ToMatchTable()),
            match.RulesVersion,
            log.Count,
            [.. from row in log where row.Seat != null select new StoredMove(row.Seat!.Value, CommandText.TryRead(row.Command!))],
            profiles,
            isSuperseded);
    }

    public async Task<bool> TryTakeOverAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await TryTakeOverAsync(database, matchId, sequence, cancellationToken);
    }

    public async Task<IReadOnlyList<ChangedProfile>?> TryVoidAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        // Before the takeover, as a take-back does it: in the other order the two could wait for each other.
        var humans = await database.MatchParticipants.Where(row => row.MatchId == matchId && row.PlayerId != null).Select(row => row.PlayerId!.Value).ToArrayAsync(cancellationToken);
        var players = await database.LockPlayersAsync(humans, cancellationToken);

        // The takeover stops a process that may still play the match.
        if (!await TryTakeOverAsync(database, matchId, sequence, cancellationToken))
        {
            return null;
        }

        var match = await database.Matches.SingleAsync(row => row.Id == matchId, cancellationToken);
        if (match.EndedAt is not null)
        {
            return null;
        }

        var endedAt = time.GetUtcNow();
        match.EndedAt = endedAt;
        var refunded = ChangeCoins(database, players.Values, GrantSource.MatchRefund, matchId, match.Entry, endedAt);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return refunded;
    }

    private static async Task<IReadOnlyList<ChangedProfile>> ChargeEntriesAsync(DurakDbContext database, MatchHeader header, long entry, CancellationToken cancellationToken)
    {
        if (entry == 0)
        {
            return [];
        }

        var players = await database.LockPlayersAsync([.. header.Seats.OfType<PlayerId>().Select(player => player.Value)], cancellationToken);
        if (players.Values.FirstOrDefault(player => player.Wallet.Coins < entry) is { } broke)
        {
            throw new InvalidOperationException($"Player {broke.Id} can no longer pay the entry of match {header.MatchId}.");
        }

        return ChangeCoins(database, players.Values, GrantSource.MatchEntry, header.MatchId, -entry, header.StartedAt);
    }

    private static List<ChangedProfile> ChangeCoins(DurakDbContext database, IEnumerable<Player> players, GrantSource source, Guid matchId, long coins, DateTimeOffset at)
    {
        if (coins == 0)
        {
            return [];
        }

        List<ChangedProfile> changed = [];
        foreach (var player in players)
        {
            player.Version++;
            database.Grant(player, source, matchId.ToString(), at, coins);
            changed.Add(new ChangedProfile(new PlayerId(player.Id), player.ToProfile()));
        }

        return changed;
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
