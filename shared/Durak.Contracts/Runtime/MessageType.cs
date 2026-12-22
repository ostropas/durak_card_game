namespace Durak.Contracts
{
    /// <summary>Names the message in <see cref="Envelope.Payload"/>. Values are part of the protocol: append only.</summary>
    public enum MessageType : ushort
    {
        Hello = 1
    }
}
