using Durak.Matches;

namespace Durak.Persistence;

public sealed class MatchParticipant
{
    public Guid MatchId { get; init; }

    public required int Seat { get; init; }

    public required Guid? PlayerId { get; init; }

    public required SeatOutcome Outcome { get; init; }

    public required int RatingDelta { get; init; }
}
