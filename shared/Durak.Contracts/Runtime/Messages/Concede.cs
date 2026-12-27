using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player gives the match up and loses it. The match ends at once for everyone at its table.</summary>
    /// <param name="MatchId">The match the sender gives up. The server ignores the message for any other match.</param>
    [MessagePackObject]
    public sealed record Concede(
        [property: Key(0)] Guid MatchId);
}
