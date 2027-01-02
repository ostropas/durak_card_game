using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Contracts;

namespace Durak.Client.Infrastructure.Network
{
    public interface IApiClient
    {
        UniTask<TablesResponse> GetTablesAsync(CancellationToken cancellation);
        UniTask PutProfileAsync(PublicProfile profile, CancellationToken cancellation);
        UniTask<ShopResponse> GetShopAsync(CancellationToken cancellation);
        UniTask PostPurchaseAsync(ShopPurchase purchase, CancellationToken cancellation);
        UniTask PostPaymentAsync(StorePayment payment, CancellationToken cancellation);
        UniTask PutLookAsync(ChosenLook look, CancellationToken cancellation);
        UniTask PostCheatAsync(Cheat cheat, CancellationToken cancellation);
    }
}
