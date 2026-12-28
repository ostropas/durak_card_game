namespace Durak.Persistence;

public sealed class Match
{
    public required Guid Id { get; init; }

    public required int RulesVersion { get; init; }

    public required byte[] Seed { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public DateTimeOffset? EndedAt { get; set; }

    public List<MatchParticipant> Participants { get; init; } = [];
}
