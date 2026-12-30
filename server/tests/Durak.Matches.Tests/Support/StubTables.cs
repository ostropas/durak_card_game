namespace Durak.Matches.Tests.Support;

internal sealed class StubTables(params TableTerms[] open) : ITableCatalog
{
    public Func<int, Task> BeforeAnswer { get; set; } = _ => Task.CompletedTask;

    public async Task<TableTerms?> FindOpenAsync(int tableId, CancellationToken cancellationToken)
    {
        await BeforeAnswer(tableId);
        return open.SingleOrDefault(terms => terms.Table.Id == tableId);
    }
}
