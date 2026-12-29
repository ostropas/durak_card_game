using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Refuses a <see cref="QueueJoin"/>; the envelope carries its request id. The player is in no queue after it.</summary>
    /// <param name="Reason">Why the player was not let in.</param>
    [MessagePackObject]
    public sealed record QueueRefused(
        [property: Key(0)] QueueRefusalReason Reason);
}
