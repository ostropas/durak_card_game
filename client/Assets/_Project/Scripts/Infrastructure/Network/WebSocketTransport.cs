using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class WebSocketTransport : IRealtimeTransport
    {
        private readonly ServerConfig _server;

        public WebSocketTransport(ServerConfig server) => _server = server;

        public async UniTask<IRealtimeConnection> ConnectAsync(CancellationToken cancellation)
        {
            var socket = new ClientWebSocket();
            try
            {
                // Unity's ClientWebSocket ignores its token between the TCP connect and the end of the handshake.
                await socket.ConnectAsync(_server.RealtimeUrl, cancellation).AsUniTask().AttachExternalCancellation(cancellation);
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
