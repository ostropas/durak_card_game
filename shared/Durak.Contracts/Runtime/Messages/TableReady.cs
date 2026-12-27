using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player sees the table of the match a <see cref="MatchFound"/> named, so its cards may be dealt.</summary>
    /// <param name="MatchId">The match the sender was told about. The server ignores the message for any other match.</param>
    [MessagePackObject]
    public sealed record TableReady(
        [property: Key(0)] Guid MatchId);
}
