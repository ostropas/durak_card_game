using Durak.Contracts;

namespace Durak.Persistence;

public sealed class Offer
{
    public required string Id { get; init; }

    public required Currency Currency { get; init; }

    public required long Price { get; init; }

    public int? Crystals { get; init; }

    public LookId? Look { get; init; }

    public required int Position { get; init; }

    public DateTimeOffset? OpensAt { get; init; }

    public DateTimeOffset? ClosesAt { get; init; }
}
