using Durak.Contracts;

namespace Durak.Server;

internal sealed class PaymentOptions
{
    public Dictionary<PaymentStore, bool> Stores { get; } = [];
}
