using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Asks for a match. A <see cref="MatchFound"/> follows when there is one, a <see cref="QueueRefused"/> when the player may not sit at the table.</summary>
    /// <param name="TableId">The table to play at, a <see cref="CatalogTable.Id"/>. Null only returns the player to their running match and never starts a search.</param>
    /// <param name="WantsTutorial">Asks for the tutorial match against a bot. Only a newcomer gets it, at a table without an entry; anyone else gets an ordinary search.</param>
    [MessagePackObject]
    public sealed record QueueJoin(
        [property: Key(0)] int? TableId = null,
        [property: Key(1)] bool WantsTutorial = false);
}
