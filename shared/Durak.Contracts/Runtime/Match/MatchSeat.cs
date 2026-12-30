using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Who holds a seat of a match.</summary>
    /// <param name="IsBot">The server plays this seat.</param>
    /// <param name="Player">Who the opponent sees at this seat; null for a bot.</param>
    [MessagePackObject]
    public sealed record MatchSeat(
        [property: Key(0)] bool IsBot,
        [property: Key(1)] PublicProfile Player = null);
}
