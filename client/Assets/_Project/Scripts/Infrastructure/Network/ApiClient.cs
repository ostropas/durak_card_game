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

        private async UniTask<T> GetAsync<T>(string path, CancellationToken cancellation)
        {
            var idToken = await _idTokens.GetAsync(forceRefresh: false, cancellation);
            using var request = UnityWebRequest.Get(_server.ApiUrl(path));
            request.SetRequestHeader("Authorization", $"Bearer {idToken}");
            request.timeout = TimeoutSeconds;
            await request.SendWebRequest().WithCancellation(cancellation);
            return ApiJson.Read<T>(request.downloadHandler.text);
        }
    }
}
