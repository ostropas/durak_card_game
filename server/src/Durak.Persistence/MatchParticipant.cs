using Durak.Matches;

namespace Durak.Persistence;

public sealed class MatchParticipant
{
    public Guid MatchId { get; init; }

    public required int Seat { get; init; }

    public required Guid? PlayerId { get; init; }

    public SeatOutcome? Outcome { get; set; }

    public int? RatingDelta { get; set; }
}
