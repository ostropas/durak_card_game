namespace Durak.Persistence;

public sealed class Wallet
{
    public Guid PlayerId { get; init; }

    public required long Coins { get; set; }

    public long Crystals { get; set; }
}
