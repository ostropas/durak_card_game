using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Stops looking for a match. Changes nothing once a match has been found.</summary>
    [MessagePackObject]
    public sealed record QueueLeave;
}
