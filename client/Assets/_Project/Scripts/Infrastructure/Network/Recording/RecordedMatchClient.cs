#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Initialization;
using Durak.Contracts;
using R3;

namespace Durak.Client.Infrastructure.Network.Recording
{
    public sealed class RecordedMatchClient : IInitializationStep, IConnectionStatusModel, IRealtimeClient, IApiClient, IDisposable
    {
        private readonly ReactiveProperty<ConnectionStatus> _status = new(ConnectionStatus.Connected);
        private readonly Subject<Envelope> _received = new();
        private readonly SerialDisposable _nextMessage = new();
        private readonly IReadOnlyList<RecordedMessage> _recording;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private int _position;
        private uint _lastRequestId;

        public RecordedMatchClient(IReadOnlyList<RecordedMessage> recording, TimeProvider time, IScopeLifetime lifetime)
        {
            _recording = recording;
            _time = time;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<ConnectionStatus> Status => _status;
        public Observable<Envelope> Received => _received;

        // The Welcome names the recorded match as still running, so the main menu offers a return to it as it does for a real one.
        // It waits for the timer, because the launch must have asked for its first scene by then, as a server's answer lets it.
        public UniTask Run(CancellationToken cancellation)
        {
            Observable.Timer(TimeSpan.Zero, _time)
                .Subscribe(this, static (_, client) => client._received.OnNext(client.WelcomeToTheMatch()))
                .AddTo(_lifetime);
            return UniTask.CompletedTask;
        }

        public uint NextRequestId() => ++_lastRequestId;

        public void SendIfConnected<T>(MessageType type, T message, uint requestId = 0)
        {
            switch (type)
            {
                case MessageType.QueueJoin:
                    _position = 0;
                    WaitForNextMessage();
                    break;
                case MessageType.QueueLeave:
                case MessageType.Concede:
                    _nextMessage.Disposable = null;
                    break;
            }
        }

        // There is no server to ask, so the menu waits for its tables and its shop.
        public UniTask<TablesResponse> GetTablesAsync(CancellationToken cancellation) => UniTask.Never<TablesResponse>(cancellation);

        public UniTask PutProfileAsync(PublicProfile profile, CancellationToken cancellation) => UniTask.Never(cancellation);

        public UniTask<ShopResponse> GetShopAsync(CancellationToken cancellation) => UniTask.Never<ShopResponse>(cancellation);

        public UniTask PostPurchaseAsync(ShopPurchase purchase, CancellationToken cancellation) => UniTask.Never(cancellation);

        public UniTask PostPaymentAsync(StorePayment payment, CancellationToken cancellation) => UniTask.Never(cancellation);

        public UniTask PutLookAsync(ChosenLook look, CancellationToken cancellation) => UniTask.Never(cancellation);

        public void Dispose()
        {
            _nextMessage.Dispose();
            _status.Dispose();
            _received.Dispose();
        }

        private Envelope WelcomeToTheMatch()
        {
            var match = ProtocolSerializer.Deserialize<MatchFound>(_recording[0].Envelope.Payload);
            return new Envelope(MessageType.Welcome, 0, ProtocolSerializer.Serialize(new Welcome(Guid.Empty, match.MatchId)));
        }

        private void WaitForNextMessage()
        {
            if (_position < _recording.Count)
            {
                _nextMessage.Disposable = Observable.Timer(_recording[_position].SincePrevious, _time)
                    .Subscribe(this, static (_, client) => client.DeliverMessage());
            }
        }

        // The next message is scheduled first: a receiver may answer this one by asking for the match again.
        private void DeliverMessage()
        {
            var envelope = _recording[_position++].Envelope;
            WaitForNextMessage();
            _received.OnNext(envelope);
        }
    }
}
#endif
