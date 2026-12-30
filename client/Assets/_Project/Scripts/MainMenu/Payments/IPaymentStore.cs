using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Contracts;

namespace Durak.Client.MainMenu.Payments
{
    public interface IPaymentStore
    {
        string PriceOf(ShopOffer offer);

        UniTask<StorePayment> PayOrNullWhenCancelledAsync(ShopOffer offer, CancellationToken cancellation);

        // The store returns a payment here, after a restart of the game too, until it is told that the payment is finished.
        UniTask<IReadOnlyList<StorePayment>> GetUnfinishedAsync(CancellationToken cancellation);

        UniTask FinishAsync(StorePayment payment, CancellationToken cancellation);
    }
}
