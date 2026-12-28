namespace Durak.Persistence;

public sealed class LoggedCommand
{
    public required Guid MatchId { get; init; }

    public required int Seq { get; init; }

    public required int? Seat { get; init; }

    public required string? Command { get; init; }
}
