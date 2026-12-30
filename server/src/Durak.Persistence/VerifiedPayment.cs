using Durak.Domain;

namespace Durak.Persistence;

public sealed record VerifiedPayment(string TransactionId, string OfferId, PlayerId Player);
