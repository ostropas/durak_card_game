using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The defender gives up and takes the table. Sent by the client.</summary>
    /// <param name="StateVersion">The state version the player was looking at.</param>
    [MessagePackObject]
    public sealed record Take(
        [property: Key(0)] int StateVersion);
}
