using MessagePack;

namespace Durak.Contracts
{
    /// <summary>A playing card.</summary>
    /// <param name="Rank">The card's rank.</param>
    /// <param name="Suit">The card's suit.</param>
    [MessagePackObject]
    public sealed record Card(
        [property: Key(0)] Rank Rank,
        [property: Key(1)] Suit Suit);
}
