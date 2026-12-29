using MessagePack;

namespace Durak.Contracts
{
    /// <summary>A command the player may send now.</summary>
    /// <param name="Kind">Which command.</param>
    /// <param name="Card">The card to play; null for a command that plays none.</param>
    /// <param name="AttackCard">The card a defense would beat; null otherwise.</param>
    /// <param name="Price">The coins the command costs; 0 for a free one.</param>
    [MessagePackObject]
    public sealed record MatchAction(
        [property: Key(0)] MatchActionKind Kind,
        [property: Key(1)] Card Card,
        [property: Key(2)] Card AttackCard,
        [property: Key(3)] long Price = 0);
}
