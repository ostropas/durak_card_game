using System;
using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Contracts;

namespace Durak.Client.Infrastructure.Network
{
    internal sealed class WebSocketConnection : IRealtimeConnection
    {
        private const int InitialBufferBytes = 4096;

        private readonly ClientWebSocket _socket;
        private byte[] _buffer = new byte[InitialBufferBytes];

        public WebSocketConnection(ClientWebSocket socket)
        {
            _socket = socket;
        }

        public WebSocketCloseStatus? CloseStatus => _socket.CloseStatus;

        public UniTask SendAsync(Envelope envelope, CancellationToken cancellation)
        {
            var bytes = new ArraySegment<byte>(ProtocolSerializer.Serialize(envelope));
            return _socket.SendAsync(bytes, WebSocketMessageType.Binary, endOfMessage: true, cancellation).AsUniTask();
        }

        public async UniTask<Envelope> ReceiveOrNullWhenClosedAsync(CancellationToken cancellation)
        {
            var length = 0;
            while (true)
            {
                if (length == _buffer.Length)
                {
                    Array.Resize(ref _buffer, length * 2);
                }

                var free = new ArraySegment<byte>(_buffer, length, _buffer.Length - length);
                var received = await _socket.ReceiveAsync(free, cancellation).AsUniTask();
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    return null;
                }

                length += received.Count;
                if (received.EndOfMessage)
                {
                    return ProtocolSerializer.Deserialize<Envelope>(_buffer.AsSpan(0, length));
                }
            }
        }

        public void Dispose() => _socket.Dispose();
    }
}
