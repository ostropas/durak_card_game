namespace Durak.Domain;

public sealed class CommandResult
{
    private CommandResult(RejectionReason? rejection, IReadOnlyList<GameEvent> events)
    {
        Rejection = rejection;
        Events = events;
    }

    public RejectionReason? Rejection { get; }

    public IReadOnlyList<GameEvent> Events { get; }

    public bool IsAccepted => Rejection is null;

    public static CommandResult Accepted(IReadOnlyList<GameEvent> events)
    {
        return new CommandResult(null, events);
    }

    public static CommandResult Rejected(RejectionReason reason)
    {
        return new CommandResult(reason, []);
    }
}
