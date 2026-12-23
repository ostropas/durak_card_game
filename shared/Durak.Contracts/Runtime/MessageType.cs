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
        MatchUpdate = 8
    }
}
