using Durak.Contracts;
using Durak.Persistence;

namespace Durak.Server;

internal interface IPaymentVerifier
{
    PaymentStore Store { get; }

    Task<VerifiedPayment?> VerifyAsync(string proof, CancellationToken cancellationToken);
}
