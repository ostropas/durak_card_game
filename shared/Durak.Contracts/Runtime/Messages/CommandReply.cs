using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Answers one match command; the envelope carries the command's request id.</summary>
    /// <param name="Outcome">What became of the command.</param>
    /// <param name="Reason">Why it was rejected; null unless <paramref name="Outcome"/> is <see cref="CommandOutcome.Rejected"/>.</param>
    [MessagePackObject]
    public sealed record CommandReply(
        [property: Key(0)] CommandOutcome Outcome,
        [property: Key(1)] RejectionReason? Reason);
}
