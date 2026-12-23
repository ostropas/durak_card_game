using MessagePack;

namespace Durak.Contracts
{
    /// <summary>An attacking card and its answer.</summary>
    /// <param name="Attack">The attacking card.</param>
    /// <param name="Defense">The card that beat it, or null.</param>
    [MessagePackObject]
    public sealed record TableSlot(
        [property: Key(0)] Card Attack,
        [property: Key(1)] Card Defense);
}
