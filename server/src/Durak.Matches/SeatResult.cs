using Durak.Domain;

namespace Durak.Matches;

public sealed record SeatResult(PlayerId? Player, SeatOutcome Outcome);
