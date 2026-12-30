using Durak.Contracts;

namespace Durak.Persistence;

public sealed class OwnedLook
{
    public static IReadOnlyList<LookId> OwnedByEveryone { get; } = [LookId.EmeraldBack, LookId.GreenFelt];

    public required Guid PlayerId { get; init; }

    public required LookId Look { get; init; }

    public required DateTimeOffset AcquiredAt { get; init; }
}
