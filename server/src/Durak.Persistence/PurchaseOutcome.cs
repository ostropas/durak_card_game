using Durak.Matches;

namespace Durak.Persistence;

public abstract record PurchaseOutcome
{
    public sealed record Owned(PlayerProfile Buyer) : PurchaseOutcome;

    public sealed record NotOffered : PurchaseOutcome;

    public sealed record NotCovered : PurchaseOutcome;
}
