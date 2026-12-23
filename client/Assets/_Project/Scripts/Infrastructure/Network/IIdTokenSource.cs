using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Network
{
    public interface IIdTokenSource
    {
        UniTask<string> GetAsync(bool forceRefresh, CancellationToken cancellation);
    }
}
