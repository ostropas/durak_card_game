using System;
using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Contracts;

namespace Durak.Client.Infrastructure.Network
{
    public interface IRealtimeConnection : IDisposable
    {
        WebSocketCloseStatus? CloseStatus { get; }
        UniTask SendAsync(Envelope envelope, CancellationToken cancellation);
        UniTask<Envelope> ReceiveOrNullWhenClosedAsync(CancellationToken cancellation);
    }
}
