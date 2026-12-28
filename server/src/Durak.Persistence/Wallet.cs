namespace Durak.Persistence;

public sealed class Wallet
{
    public Guid PlayerId { get; init; }

    public required long Coins { get; init; }
}
