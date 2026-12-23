using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player throws nothing more into this bout. Sent by the client.</summary>
    /// <param name="StateVersion">The state version the player was looking at.</param>
    [MessagePackObject]
    public sealed record Done(
        [property: Key(0)] int StateVersion);
}
