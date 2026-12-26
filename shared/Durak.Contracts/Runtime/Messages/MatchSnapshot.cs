using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The whole state of a match, sent to a player who joins it.</summary>
    /// <param name="StateVersion">The number of commands the match has accepted.</param>
    /// <param name="View">The match as the receiving player may see it.</param>
    /// <param name="AvailableActions">Every command the receiving player may send at this version.</param>
    /// <param name="Clocks">The turn time of every player the match waits for. A bot has none.</param>
    /// <param name="Statuses">Who is at every seat, in playing order. <see cref="SeatStatusChanged"/> reports each later change.</param>
    [MessagePackObject]
    public sealed record MatchSnapshot(
        [property: Key(0)] int StateVersion,
        [property: Key(1)] MatchView View,
        [property: Key(2)] MatchAction[] AvailableActions,
        [property: Key(3)] SeatClock[] Clocks = null,
        [property: Key(4)] SeatStatus[] Statuses = null);
}
