using MessagePack;

namespace Durak.Contracts
{
    /// <summary>A player lost the connection, came back, or a bot took the seat over. The state of the match stays the same.</summary>
    /// <param name="Seat">The seat of another player, never the receiving player's own.</param>
    /// <param name="Status">Who is at the seat now.</param>
    [MessagePackObject]
    public sealed record SeatStatusChanged(
        [property: Key(0)] int Seat,
        [property: Key(1)] SeatStatus Status);
}
