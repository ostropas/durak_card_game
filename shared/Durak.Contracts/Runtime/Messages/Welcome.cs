using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Accepts a <see cref="Hello"/>: from now on the connection belongs to the player.</summary>
    /// <param name="PlayerId">The player's id, the same on every connection.</param>
    [MessagePackObject]
    public sealed record Welcome(
        [property: Key(0)] Guid PlayerId);
}
