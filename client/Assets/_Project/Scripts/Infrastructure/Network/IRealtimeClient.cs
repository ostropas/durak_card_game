using Durak.Contracts;
using R3;

namespace Durak.Client.Infrastructure.Network
{
    public interface IRealtimeClient
    {
        Observable<Envelope> Received { get; }

        void SendIfConnected<T>(MessageType type, T message, uint requestId = 0);
    }
}
