using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Contracts;
using UnityEngine.Networking;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class ApiClient : IApiClient
    {
        private const int TimeoutSeconds = 10;

        private readonly ServerConfig _server;
        private readonly IIdTokenSource _idTokens;

        public ApiClient(ServerConfig server, IIdTokenSource idTokens)
        {
            _server = server;
            _idTokens = idTokens;
        }

        public UniTask<TablesResponse> GetTablesAsync(CancellationToken cancellation) => GetAsync<TablesResponse>("/v1/tables", cancellation);

        public UniTask PutProfileAsync(PublicProfile profile, CancellationToken cancellation) =>
            SendAsync(UnityWebRequest.kHttpVerbPUT, "/v1/profile", profile, cancellation);

        public UniTask<ShopResponse> GetShopAsync(CancellationToken cancellation) => GetAsync<ShopResponse>("/v1/shop", cancellation);

        public UniTask PostPurchaseAsync(ShopPurchase purchase, CancellationToken cancellation) =>
            SendAsync(UnityWebRequest.kHttpVerbPOST, "/v1/shop/purchases", purchase, cancellation);

        public UniTask PostPaymentAsync(StorePayment payment, CancellationToken cancellation) =>
            SendAsync(UnityWebRequest.kHttpVerbPOST, "/v1/shop/payments", payment, cancellation);

        public UniTask PutLookAsync(ChosenLook look, CancellationToken cancellation) =>
            SendAsync(UnityWebRequest.kHttpVerbPUT, "/v1/looks", look, cancellation);

        private async UniTask<T> GetAsync<T>(string path, CancellationToken cancellation)
        {
            using var request = UnityWebRequest.Get(_server.ApiUrl(path));
            await SendAsync(request, cancellation);
            return ApiJson.Read<T>(request.downloadHandler.text);
        }

        private async UniTask SendAsync<T>(string method, string path, T body, CancellationToken cancellation)
        {
            // UnityWebRequest.Post would encode the text as a form.
            using var request = UnityWebRequest.Put(_server.ApiUrl(path), ApiJson.Write(body));
            request.method = method;
            request.SetRequestHeader("Content-Type", "application/json");
            await SendAsync(request, cancellation);
        }

        private async UniTask SendAsync(UnityWebRequest request, CancellationToken cancellation)
        {
            var idToken = await _idTokens.GetAsync(forceRefresh: false, cancellation);
            request.SetRequestHeader("Authorization", $"Bearer {idToken}");
            request.timeout = TimeoutSeconds;
            try
            {
                await request.SendWebRequest().WithCancellation(cancellation);
            }
            catch (UnityWebRequestException exception) when (exception.ResponseCode is >= 400 and < 500)
            {
                throw new ApiRefusalException(exception.Message, exception);
            }
        }
    }
}
