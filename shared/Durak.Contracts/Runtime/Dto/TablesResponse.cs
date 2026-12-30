namespace Durak.Contracts
{
    /// <summary>The answer to <c>GET /v1/tables</c>, as JSON with camelCase names. It is the same for every player: a table above their rating or coins is in it too.</summary>
    /// <param name="Tables">Every table that is open now, by entry, lowest first, except those that are open only for an event.</param>
    /// <param name="Events">Every event that is running now, the one that ends first on top. Its table is in <paramref name="Tables"/> too when it is also open without the event.</param>
    public sealed record TablesResponse(
        CatalogTable[] Tables,
        CatalogEvent[] Events);
}
