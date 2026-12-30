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

        UniTask<IReadOnlyList<StorePayment>> GetUnfinishedAsync(CancellationToken cancellation);

        UniTask FinishAsync(StorePayment payment, CancellationToken cancellation);
    }
}
