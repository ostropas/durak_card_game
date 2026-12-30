using Durak.Contracts;

namespace Durak.Persistence;

public sealed class ScheduledEvent
{
    public int Id { get; init; }

    public required EventTheme Theme { get; init; }

    public required int TableId { get; init; }

    public required DateTimeOffset StartsAt { get; init; }

    public required DateTimeOffset EndsAt { get; init; }

    public long? BoostPrize { get; init; }
}
