namespace Durak.Persistence;

public sealed class Match
{
    public required Guid Id { get; init; }

    public required byte[] Seed { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public required DateTimeOffset EndedAt { get; init; }

    public List<MatchParticipant> Participants { get; init; } = [];
}
