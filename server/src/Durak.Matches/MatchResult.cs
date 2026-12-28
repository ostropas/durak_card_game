namespace Durak.Matches;

public sealed record MatchResult(Guid MatchId, DateTimeOffset EndedAt, IReadOnlyList<SeatResult> Seats);
