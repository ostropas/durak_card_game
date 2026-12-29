using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The defender passes the attack on with a card of the same rank and becomes the attacker. Sent by the client.</summary>
    /// <param name="StateVersion">The state version the player was looking at.</param>
    /// <param name="Card">The card to add to the attack.</param>
    [MessagePackObject]
    public sealed record Transfer(
        [property: Key(0)] int StateVersion,
        [property: Key(1)] Card Card);
}
