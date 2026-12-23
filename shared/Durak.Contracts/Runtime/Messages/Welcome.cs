using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Accepts a <see cref="Hello"/>: from now on the connection belongs to the player.</summary>
    /// <param name="PlayerId">The player's id, the same on every connection.</param>
    /// <param name="ActiveMatchId">The match the player is still in, which <see cref="QueueJoin"/> returns them to; null without one.</param>
    [MessagePackObject]
    public sealed record Welcome(
        [property: Key(0)] Guid PlayerId,
        [property: Key(1)] Guid? ActiveMatchId = null);
}
