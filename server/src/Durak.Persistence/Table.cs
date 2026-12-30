using Durak.Matches;

namespace Durak.Persistence;

public sealed class Table
{
    public required int Id { get; init; }

    public required long Entry { get; init; }

    public required long Prize { get; init; }

    public int? MinRating { get; init; }

    public required int TurnSeconds { get; init; }

    public DateTimeOffset? OpensAt { get; init; }

    public DateTimeOffset? ClosesAt { get; init; }

    public bool EventOnly { get; init; }

    public long PrizeDuring(ScheduledEvent? running)
    {
        return running?.BoostPrize ?? Prize;
    }

    public MatchTable ToMatchTable()
    {
        return new MatchTable(Id, TimeSpan.FromSeconds(TurnSeconds));
    }
}
