namespace Durak.Contracts
{
    /// <summary>An open table of the server's catalog.</summary>
    /// <param name="Id">Names the table in <see cref="QueueJoin"/> and <see cref="MatchFound"/>.</param>
    /// <param name="Entry">The coins a seat costs, charged when the match is dealt; 0 at a free table.</param>
    /// <param name="Prize">The coins the winner gets now, also when an event raises the prize.</param>
    /// <param name="MinRating">The rating the table opens at; null when it is open to everyone.</param>
    public sealed record CatalogTable(
        int Id,
        long Entry,
        long Prize,
        int? MinRating);
}
