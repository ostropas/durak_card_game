using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Network
{
    public interface IRealtimeTransport
    {
        UniTask<IRealtimeConnection> ConnectAsync(CancellationToken cancellation);
    }
}
