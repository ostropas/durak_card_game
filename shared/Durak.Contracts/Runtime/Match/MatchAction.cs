using MessagePack;

namespace Durak.Contracts
{
    /// <summary>A command the player may send now.</summary>
    /// <param name="Kind">Which command.</param>
    /// <param name="Card">The card to play; null for a take and a done.</param>
    /// <param name="AttackCard">The card a defense would beat; null otherwise.</param>
    [MessagePackObject]
    public sealed record MatchAction(
        [property: Key(0)] MatchActionKind Kind,
        [property: Key(1)] Card Card,
        [property: Key(2)] Card AttackCard);
}
