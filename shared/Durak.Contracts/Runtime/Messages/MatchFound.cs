using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>
    /// The player is in a match, new or already running. A <see cref="MatchSnapshot"/> follows at once when the match is already dealt.
    /// A new match is dealt once every player has sent <see cref="TableReady"/>, or when the server stops waiting for them.
    /// </summary>
    /// <param name="MatchId">The match, as the server's log names it.</param>
    /// <param name="Seats">Who plays, in playing order.</param>
    /// <param name="TableId">The table of the match, a <see cref="CatalogTable.Id"/>; null for a match dealt before there were tables.</param>
    /// <param name="Seat">The receiving player's index in <paramref name="Seats"/>.</param>
    /// <param name="IsTutorial">Whether the match teaches the game: it is always the same deal, its first moves are the only ones offered, and no turn has a clock.</param>
    [MessagePackObject]
    public sealed record MatchFound(
        [property: Key(0)] Guid MatchId,
        [property: Key(1)] MatchSeat[] Seats,
        [property: Key(2)] int? TableId = null,
        [property: Key(3)] int Seat = 0,
        [property: Key(4)] bool IsTutorial = false);
}
