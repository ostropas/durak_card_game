using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class TableStore(IDbContextFactory<DurakDbContext> databases, TimeProvider time) : ITableCatalog
{
    public async Task<IReadOnlyList<Table>> ListOpenAsync(CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await OpenTables(database).OrderBy(table => table.Entry).ThenBy(table => table.Id).ToListAsync(cancellationToken);
    }

    public async Task<TableTerms?> FindOpenAsync(int tableId, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await OpenTables(database)
            .Where(table => table.Id == tableId)
            .Select(table => new TableTerms(table.ToMatchTable(), table.Entry, table.MinRating))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<Table> OpenTables(DurakDbContext database)
    {
        var now = time.GetUtcNow();
        return database.Tables.AsNoTracking().Where(table => (table.OpensAt == null || table.OpensAt <= now) && (table.ClosesAt == null || table.ClosesAt > now));
    }
}
