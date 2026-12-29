using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The match as one player may see it. A seat is an index into the match's list of players, in playing order.</summary>
    /// <param name="Seat">The player's own seat.</param>
    /// <param name="Hand">The player's own cards.</param>
    /// <param name="CardCounts">How many cards each seat holds.</param>
    /// <param name="Table">The current bout.</param>
    /// <param name="Trump">The trump card, which lies under the deck and is drawn last.</param>
    /// <param name="DeckCount">Cards left to draw, the trump card included.</param>
    /// <param name="DiscardCount">Cards out of the game.</param>
    /// <param name="Attacker">The seat that opens the bout, or the one that transferred it last.</param>
    /// <param name="Defender">The seat that defends.</param>
    /// <param name="Phase">The stage of the bout.</param>
    /// <param name="Loser">The losing seat; null while the match runs and after a draw.</param>
    [MessagePackObject]
    public sealed record MatchView(
        [property: Key(0)] int Seat,
        [property: Key(1)] Card[] Hand,
        [property: Key(2)] int[] CardCounts,
        [property: Key(3)] TableSlot[] Table,
        [property: Key(4)] Card Trump,
        [property: Key(5)] int DeckCount,
        [property: Key(6)] int DiscardCount,
        [property: Key(7)] int Attacker,
        [property: Key(8)] int Defender,
        [property: Key(9)] MatchPhase Phase,
        [property: Key(10)] int? Loser);
}
