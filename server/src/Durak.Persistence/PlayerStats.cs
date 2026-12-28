namespace Durak.Persistence;

public sealed class PlayerStats
{
    public Guid PlayerId { get; init; }

    public required int Rating { get; init; }
}
