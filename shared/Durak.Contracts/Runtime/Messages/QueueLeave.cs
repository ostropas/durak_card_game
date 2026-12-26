using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Leaves the table. It ends the search for a match, and in a running match a bot plays the seat until <see cref="QueueJoin"/> returns the player to it.</summary>
    [MessagePackObject]
    public sealed record QueueLeave;
}
