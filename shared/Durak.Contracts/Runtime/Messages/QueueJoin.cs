using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Asks for a match. A <see cref="MatchFound"/> follows when there is one.</summary>
    [MessagePackObject]
    public sealed record QueueJoin;
}
