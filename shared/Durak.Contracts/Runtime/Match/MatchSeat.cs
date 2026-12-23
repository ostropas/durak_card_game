using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Who holds a seat of a match.</summary>
    /// <param name="IsBot">The server plays this seat.</param>
    [MessagePackObject]
    public sealed record MatchSeat(
        [property: Key(0)] bool IsBot);
}
