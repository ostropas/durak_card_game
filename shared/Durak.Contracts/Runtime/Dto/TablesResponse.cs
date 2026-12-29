namespace Durak.Contracts
{
    /// <summary>The answer to <c>GET /v1/tables</c>, as JSON with camelCase names.</summary>
    /// <param name="Tables">Every table that is open now, by entry, lowest first. The list is the same for every player: a table above their rating or coins is in it too.</param>
    public sealed record TablesResponse(
        CatalogTable[] Tables);
}
