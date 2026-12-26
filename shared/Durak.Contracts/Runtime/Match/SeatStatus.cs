namespace Durak.Contracts
{
    /// <summary>Who is at a seat of a match right now. Values are part of the protocol: append only.</summary>
    public enum SeatStatus
    {
        Connected = 0,
        Disconnected = 1,
        PlayedByBot = 2
    }
}
