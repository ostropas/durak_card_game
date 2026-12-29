using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player pays the offered price and gets the card they played last back into the hand. Sent by the client.</summary>
    /// <param name="StateVersion">The state version the player was looking at.</param>
    [MessagePackObject]
    public sealed record TakeBack(
        [property: Key(0)] int StateVersion);
}
