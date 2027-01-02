using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class CheatStore(IDbContextFactory<DurakDbContext> databases, TimeProvider time)
{
    public async Task<PlayerProfile?> ApplyAsync(PlayerId player, Cheat cheat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cheat);

        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!(await database.LockPlayersAsync([player.Value], cancellationToken)).TryGetValue(player.Value, out var row))
        {
            return null;
        }

        var source = cheat.Id.ToString();
        if (await database.RewardGrants.AnyAsync(grant => grant.SourceType == GrantSource.Cheat && grant.SourceId == source && grant.PlayerId == player.Value, cancellationToken))
        {
            return row.ToProfile();
        }

        row.Version++;
        row.Stats.Rating = cheat.Rating ?? row.Stats.Rating;
        database.Grant(row, GrantSource.Cheat, source, time.GetUtcNow(), cheat.Coins, cheat.Crystals);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return row.ToProfile();
    }
}
