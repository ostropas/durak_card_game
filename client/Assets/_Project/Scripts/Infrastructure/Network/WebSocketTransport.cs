using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class WebSocketTransport : IRealtimeTransport
    {
        public async UniTask<IRealtimeConnection> ConnectAsync(CancellationToken cancellation)
        {
            var socket = new ClientWebSocket();
            try
            {
                // Unity's ClientWebSocket ignores its token between the TCP connect and the end of the handshake.
                await socket.ConnectAsync(ServerAddress.Realtime, cancellation).AsUniTask().AttachExternalCancellation(cancellation);
                return new WebSocketConnection(socket);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }
}
