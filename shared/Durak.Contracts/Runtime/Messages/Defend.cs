using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Beats an attacking card. Sent by the client.</summary>
    /// <param name="StateVersion">The state version the player was looking at.</param>
    /// <param name="AttackCard">The card on the table to beat.</param>
    /// <param name="Card">The card that beats it.</param>
    [MessagePackObject]
    public sealed record Defend(
        [property: Key(0)] int StateVersion,
        [property: Key(1)] Card AttackCard,
        [property: Key(2)] Card Card);
}
