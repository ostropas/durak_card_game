using MessagePack;

namespace Durak.Contracts
{
    /// <summary>One thing that happened in the match. The fields an event does not use are null or 0, and a reader skips a kind it does not know.</summary>
    /// <param name="Kind">What happened.</param>
    /// <param name="Seat">Whose event it is: the new attacker of a changed turn, the player who conceded, the loser of an ended game (null for a draw).</param>
    /// <param name="Card">The card played by an attack, a defense or a transfer, or the one taken back.</param>
    /// <param name="AttackCard">The card a defense beat.</param>
    /// <param name="Count">How many cards were beaten, taken or drawn.</param>
    [MessagePackObject]
    public sealed record MatchEvent(
        [property: Key(0)] MatchEventKind Kind,
        [property: Key(1)] int? Seat,
        [property: Key(2)] Card Card,
        [property: Key(3)] Card AttackCard,
        [property: Key(4)] int Count);
}
