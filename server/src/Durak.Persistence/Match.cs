namespace Durak.Persistence;

public sealed class Match
{
    public required Guid Id { get; init; }

    public required int RulesVersion { get; init; }

    public required byte[] Seed { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public DateTimeOffset? EndedAt { get; set; }

    public int TableId { get; init; }

    public required Table Table { get; init; }

    public int? EventId { get; init; }

    public required long Entry { get; init; }

    public required long Prize { get; init; }

    public List<MatchParticipant> Participants { get; init; } = [];
}
