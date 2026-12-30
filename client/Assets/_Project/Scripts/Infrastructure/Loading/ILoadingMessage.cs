using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Loading
{
    public interface ILoadingMessage
    {
        UniTask ShowMessageAsync(string message, CancellationToken cancellation);
        void HideMessage();
    }
}
