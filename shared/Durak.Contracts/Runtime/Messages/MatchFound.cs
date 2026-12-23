using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player is in a match, new or already running. A <see cref="MatchSnapshot"/> follows.</summary>
    /// <param name="MatchId">The match, as the server's log names it.</param>
    /// <param name="Seats">Who plays, in playing order. <see cref="MatchView.Seat"/> is the receiving player's index.</param>
    [MessagePackObject]
    public sealed record MatchFound(
        [property: Key(0)] Guid MatchId,
        [property: Key(1)] MatchSeat[] Seats);
}
