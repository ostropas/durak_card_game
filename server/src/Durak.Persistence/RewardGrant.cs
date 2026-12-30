namespace Durak.Persistence;

public sealed class RewardGrant
{
    public required GrantSource SourceType { get; init; }

    public required string SourceId { get; init; }

    public required Guid PlayerId { get; init; }

    public required long Coins { get; init; }

    public required long Crystals { get; init; }

    public required DateTimeOffset GrantedAt { get; init; }
}
