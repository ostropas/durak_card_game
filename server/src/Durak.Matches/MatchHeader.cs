using Durak.Domain;

namespace Durak.Matches;

public sealed record MatchHeader(Guid MatchId, byte[] Seed, DateTimeOffset StartedAt, IReadOnlyList<PlayerId?> Seats, MatchTable Table);
