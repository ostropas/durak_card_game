using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The state after an accepted command, sent to every player of the match.</summary>
    /// <param name="StateVersion">The version the command led to: the previous one plus one.</param>
    /// <param name="Events">What happened, in order. For animation only: the state is in <paramref name="View"/>.</param>
    /// <param name="View">The match as the receiving player may see it.</param>
    /// <param name="AvailableActions">Every command the receiving player may send at this version.</param>
    /// <param name="Clocks">The turn time of every player the match waits for. A bot has none.</param>
    [MessagePackObject]
    public sealed record MatchUpdate(
        [property: Key(0)] int StateVersion,
        [property: Key(1)] MatchEvent[] Events,
        [property: Key(2)] MatchView View,
        [property: Key(3)] MatchAction[] AvailableActions,
        [property: Key(4)] SeatClock[] Clocks = null);
}
