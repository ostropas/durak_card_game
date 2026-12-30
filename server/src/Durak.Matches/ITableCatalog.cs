namespace Durak.Matches;

public interface ITableCatalog
{
    Task<TableTerms?> FindOpenAsync(int tableId, CancellationToken cancellationToken);
}
