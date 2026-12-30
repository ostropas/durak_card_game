using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Contracts;

namespace Durak.Client.Infrastructure.Network
{
    public interface IApiClient
    {
        UniTask<TablesResponse> GetTablesAsync(CancellationToken cancellation);
    }
}
