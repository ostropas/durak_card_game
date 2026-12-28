namespace Durak.Matches;

public sealed record MatchResult(Guid MatchId, DateTimeOffset StartedAt, DateTimeOffset EndedAt, IReadOnlyList<SeatResult> Seats);
