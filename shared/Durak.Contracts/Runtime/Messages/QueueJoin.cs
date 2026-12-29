using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Asks for a match. A <see cref="MatchFound"/> follows when there is one, a <see cref="QueueRefused"/> when the player may not sit at the table.</summary>
    /// <param name="TableId">The table to play at, a <see cref="CatalogTable.Id"/>. Null only returns the player to their running match and never starts a search.</param>
    [MessagePackObject]
    public sealed record QueueJoin(
        [property: Key(0)] int? TableId = null);
}
