using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Opens a bout or throws a card in. Sent by the client.</summary>
    /// <param name="StateVersion">The state version the player was looking at.</param>
    /// <param name="Card">The card to play.</param>
    [MessagePackObject]
    public sealed record Attack(
        [property: Key(0)] int StateVersion,
        [property: Key(1)] Card Card);
}
