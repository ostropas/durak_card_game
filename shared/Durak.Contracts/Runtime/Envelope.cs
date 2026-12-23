using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The frame around every realtime message.</summary>
    /// <param name="Type">The type of the message in <paramref name="Payload"/>.</param>
    /// <param name="RequestId">Chosen by the client for a request and echoed in its reply; 0 otherwise.</param>
    /// <param name="Payload">The message, serialized with <see cref="ProtocolSerializer"/>; empty for a type that has no message record.</param>
    [MessagePackObject]
    public sealed record Envelope(
        [property: Key(0)] MessageType Type,
        [property: Key(1)] uint RequestId,
        [property: Key(2)] byte[] Payload);
}
