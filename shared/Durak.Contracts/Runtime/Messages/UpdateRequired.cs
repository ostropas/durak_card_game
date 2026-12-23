using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Refuses a <see cref="Hello"/> from a client that is too old. The server closes the connection after it.</summary>
    /// <param name="MinVersion">The lowest <see cref="ProtocolVersion.Current"/> the server accepts.</param>
    [MessagePackObject]
    public sealed record UpdateRequired(
        [property: Key(0)] int MinVersion);
}
