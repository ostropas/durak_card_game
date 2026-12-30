using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class TableStore(IDbContextFactory<DurakDbContext> databases, TimeProvider time) : ITableCatalog
{
    public async Task<IReadOnlyList<OpenTable>> ListOpenAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await OpenTables(database, now)
            .OrderBy(table => table.Entry)
            .ThenBy(table => table.Id)
            .LeftJoin(database.EventsRunningAt(now), table => table.Id, running => running.TableId, (table, running) => new OpenTable(table, running))
            .ToListAsync(cancellationToken);
    }

    public async Task<TableTerms?> FindOpenAsync(int tableId, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await OpenTables(database, time.GetUtcNow())
            .Where(table => table.Id == tableId)
            .Select(table => new TableTerms(table.ToMatchTable(), table.Entry, table.MinRating))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static IQueryable<Table> OpenTables(DurakDbContext database, DateTimeOffset now)
    {
        var running = database.EventsRunningAt(now);
        return database.Tables
            .AsNoTracking()
            .Where(table => (table.OpensAt == null || table.OpensAt <= now) && (table.ClosesAt == null || table.ClosesAt > now))
            .Where(table => !table.EventOnly || running.Any(row => row.TableId == table.Id));
    }
}
