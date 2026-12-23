using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The time a seat has left for the move the match waits for. When it runs out, the server moves for the player.</summary>
    /// <param name="Seat">The seat the match waits for.</param>
    /// <param name="RemainingMilliseconds">What is left at the moment the message is sent.</param>
    /// <param name="TurnMilliseconds">The time a whole turn has.</param>
    [MessagePackObject]
    public sealed record SeatClock(
        [property: Key(0)] int Seat,
        [property: Key(1)] int RemainingMilliseconds,
        [property: Key(2)] int TurnMilliseconds);
}
