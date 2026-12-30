using Durak.Contracts;

namespace Durak.Persistence;

public sealed class Payment
{
    public required PaymentStore Store { get; init; }

    public required string TransactionId { get; init; }

    public required Guid PlayerId { get; init; }

    public required string OfferId { get; init; }

    public required DateTimeOffset PaidAt { get; init; }
}
