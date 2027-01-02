using System.Net;
using System.Text;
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

        public UniTask PostCheatAsync(Cheat cheat, CancellationToken cancellation) =>
            SendAsync(UnityWebRequest.kHttpVerbPOST, "/v1/cheats", cheat, cancellation);

        private async UniTask<T> GetAsync<T>(string path, CancellationToken cancellation) =>
            ApiJson.Read<T>(await RequestAsync(UnityWebRequest.kHttpVerbGET, path, bodyOrNull: null, cancellation));

        private async UniTask SendAsync<T>(string method, string path, T body, CancellationToken cancellation) =>
            await RequestAsync(method, path, ApiJson.Write(body), cancellation);

        private async UniTask<string> RequestAsync(string method, string path, string bodyOrNull, CancellationToken cancellation)
        {
            try
            {
                return await RequestOnceAsync(method, path, bodyOrNull, forceTokenRefresh: false, cancellation);
            }
            catch (ApiRefusalException refusal) when (refusal.StatusCode == (long)HttpStatusCode.Unauthorized)
            {
                return await RequestOnceAsync(method, path, bodyOrNull, forceTokenRefresh: true, cancellation);
            }
        }

        private async UniTask<string> RequestOnceAsync(
            string method,
            string path,
            string bodyOrNull,
            bool forceTokenRefresh,
            CancellationToken cancellation)
        {
            var idToken = await _idTokens.GetAsync(forceTokenRefresh, cancellation);
            using var request = new UnityWebRequest(_server.ApiUrl(path), method);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("Authorization", $"Bearer {idToken}");
            if (bodyOrNull != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(bodyOrNull));
                request.SetRequestHeader("Content-Type", "application/json");
            }

            try
            {
                await request.SendWebRequest().WithCancellation(cancellation);
            }
            catch (UnityWebRequestException exception) when (IsRefusal(exception.ResponseCode))
            {
                throw new ApiRefusalException(exception.ResponseCode, exception.Message, exception);
            }

            return request.downloadHandler.text;
        }

        private static bool IsRefusal(long statusCode) =>
            statusCode is >= 400 and < 500 and not ((long)HttpStatusCode.RequestTimeout or (long)HttpStatusCode.TooManyRequests);
    }
}
