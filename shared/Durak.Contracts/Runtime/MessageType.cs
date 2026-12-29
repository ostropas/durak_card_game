namespace Durak.Contracts
{
    /// <summary>Names the message in <see cref="Envelope.Payload"/>. Values are part of the protocol: append only.</summary>
    public enum MessageType : ushort
    {
        Hello = 1,
        Attack = 2,
        Defend = 3,
        Take = 4,
        Done = 5,
        CommandReply = 6,
        MatchSnapshot = 7,
        MatchUpdate = 8,
        Welcome = 9,
        UpdateRequired = 10,
        SessionReplaced = 11,
        Ping = 12,
        Pong = 13,
        QueueJoin = 14,
        MatchFound = 15,
        QueueLeave = 16,
        SeatStatusChanged = 17,
        TableReady = 18,
        Concede = 19,
        ProfileChanged = 20,
        MatchEnded = 21,
        Transfer = 22,
        TakeBack = 23,
        QueueRefused = 24
    }
}
