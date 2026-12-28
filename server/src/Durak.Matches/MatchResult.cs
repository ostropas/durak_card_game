using Durak.Domain;

namespace Durak.Matches;

public sealed record MatchResult(Guid MatchId, DateTimeOffset EndedAt, IReadOnlyList<SeatResult> Seats)
{
    public static MatchResult Of(Guid matchId, DurakGame game, IReadOnlyList<PlayerId?> seats, DateTimeOffset endedAt)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(seats);

        var loser = game.GetViewFor(game.Seats[0]).Loser;
        return new MatchResult(matchId, endedAt, [.. seats.Select((player, seat) => new SeatResult(player, OutcomeOf(game.Seats[seat], loser)))]);
    }

    private static SeatOutcome OutcomeOf(PlayerId player, PlayerId? loser)
    {
        if (loser is null)
        {
            return SeatOutcome.Drawn;
        }

        return player == loser ? SeatOutcome.Lost : SeatOutcome.Won;
    }
}
