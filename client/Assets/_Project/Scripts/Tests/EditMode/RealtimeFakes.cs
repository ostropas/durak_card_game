using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Firebase;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeConnectionStatus : IConnectionStatusModel
    {
        public readonly ReactiveProperty<ConnectionStatus> Value;

        public FakeConnectionStatus(ConnectionStatus start) => Value = new ReactiveProperty<ConnectionStatus>(start);

        public ReadOnlyReactiveProperty<ConnectionStatus> Status => Value;
    }

    internal sealed class FakeGuestAccount : IGuestAccount
    {
        public bool IsSignedOut;

        public void SignOut() => IsSignedOut = true;
    }

    internal sealed class FakeIdTokenSource : IIdTokenSource
    {
        public readonly List<bool> Refreshes = new();
        public Exception Failure;
        public UniTaskCompletionSource<string> Pending;

        public UniTask<string> GetAsync(bool forceRefresh, CancellationToken cancellation)
        {
            Refreshes.Add(forceRefresh);
            if (Pending != null)
            {
                return Pending.Task.AttachExternalCancellation(cancellation);
            }

            return Failure == null ? UniTask.FromResult($"token {Refreshes.Count}") : UniTask.FromException<string>(Failure);
        }
    }

    internal sealed class FakeApiClient : IApiClient
    {
        public int Requests;

        public int ShopRequests;

        public readonly List<PublicProfile> Profiles = new();
        public readonly List<ShopPurchase> Purchases = new();
        public readonly List<ChosenLook> Looks = new();
        public readonly List<StorePayment> Payments = new();
        public readonly List<Cheat> Cheats = new();

        private UniTaskCompletionSource<TablesResponse> _pending;
        private UniTaskCompletionSource<ShopResponse> _pendingShop;
        private UniTaskCompletionSource _pendingProfile;
        private readonly List<UniTaskCompletionSource> _pendingOrders = new();

        public UniTask<TablesResponse> GetTablesAsync(CancellationToken cancellation)
        {
            Requests++;
            _pending = new UniTaskCompletionSource<TablesResponse>();
            return _pending.Task.AttachExternalCancellation(cancellation);
        }

        public UniTask PutProfileAsync(PublicProfile profile, CancellationToken cancellation)
        {
            Profiles.Add(profile);
            _pendingProfile = new UniTaskCompletionSource();
            return _pendingProfile.Task.AttachExternalCancellation(cancellation);
        }

        public UniTask<ShopResponse> GetShopAsync(CancellationToken cancellation)
        {
            ShopRequests++;
            _pendingShop = new UniTaskCompletionSource<ShopResponse>();
            return _pendingShop.Task.AttachExternalCancellation(cancellation);
        }

        public UniTask PostPurchaseAsync(ShopPurchase purchase, CancellationToken cancellation) => Order(Purchases, purchase, cancellation);

        public UniTask PostPaymentAsync(StorePayment payment, CancellationToken cancellation) => Order(Payments, payment, cancellation);

        public UniTask PutLookAsync(ChosenLook look, CancellationToken cancellation) => Order(Looks, look, cancellation);

        public UniTask PostCheatAsync(Cheat cheat, CancellationToken cancellation) => Order(Cheats, cheat, cancellation);

        public void AnswerShop(ShopResponse shop) => _pendingShop.TrySetResult(shop);

        public void FailShop() => _pendingShop.TrySetException(new InvalidOperationException("no answer"));

        public void AcceptOrder() => _pendingOrders[^1].TrySetResult();

        public void RefuseOrder() => _pendingOrders[^1].TrySetException(new ApiRefusalException(409, "refused"));

        public void LoseOrder() => LoseOrder(_pendingOrders.Count - 1);

        public void LoseOrder(int index) => _pendingOrders[index].TrySetException(new InvalidOperationException("no answer"));

        public void AcceptProfile() => _pendingProfile.TrySetResult();

        public void RefuseProfile() => _pendingProfile.TrySetException(new InvalidOperationException("no such name"));

        public void Answer(params CatalogTable[] tables) => Answer(tables, Array.Empty<CatalogEvent>());

        public void Answer(CatalogTable[] tables, params CatalogEvent[] events) => _pending.TrySetResult(new TablesResponse(tables, events));

        public void Fail() => _pending.TrySetException(new InvalidOperationException("no answer"));

        private UniTask Order<T>(List<T> orders, T order, CancellationToken cancellation)
        {
            orders.Add(order);
            _pendingOrders.Add(new UniTaskCompletionSource());
            return _pendingOrders[^1].Task.AttachExternalCancellation(cancellation);
        }
    }

    internal sealed class ExtremeRandom : IRandom
    {
        public bool Lowest;

        public int Next(int maxExclusive) => Lowest ? 0 : maxExclusive - 1;
    }

    internal static class TestRetries
    {
        public static readonly TimeSpan FirstPause = TimeSpan.FromSeconds(1);

        public static Retries On(TimeProvider time) => new(time, new ExtremeRandom());
    }

    internal sealed class FakeTransport : IRealtimeTransport
    {
        public readonly List<FakeConnection> Connections = new();
        public bool Unreachable;
        public UniTaskCompletionSource Pending;
        public int Attempts;

        public FakeConnection Last => Connections[^1];

        public async UniTask<IRealtimeConnection> ConnectAsync(CancellationToken cancellation)
        {
            Attempts++;
            if (Pending != null)
            {
                await Pending.Task.AttachExternalCancellation(cancellation);
            }

            if (Unreachable)
            {
                throw new WebSocketException("unreachable");
            }

            Connections.Add(new FakeConnection());
            return Last;
        }
    }

    internal sealed class FakeConnection : IRealtimeConnection
    {
        public readonly List<Envelope> Sent = new();
        public UniTaskCompletionSource PendingSend;
        public bool Disposed;

        private readonly Queue<Envelope> _incoming = new();
        private UniTaskCompletionSource<Envelope> _receiving;

        public WebSocketCloseStatus? CloseStatus { get; private set; }

        public int Pings => Sent.Count(envelope => envelope.Type == MessageType.Ping);

        public UniTask SendAsync(Envelope envelope, CancellationToken cancellation)
        {
            Sent.Add(envelope);
            return PendingSend?.Task ?? UniTask.CompletedTask;
        }

        public UniTask<Envelope> ReceiveOrNullWhenClosedAsync(CancellationToken cancellation)
        {
            if (_incoming.Count > 0)
            {
                return UniTask.FromResult(_incoming.Dequeue());
            }

            _receiving = new UniTaskCompletionSource<Envelope>();
            return _receiving.Task.AttachExternalCancellation(cancellation);
        }

        public void Receive(MessageType type) => Receive(type, Array.Empty<byte>());

        public void Receive<T>(MessageType type, T message) => Receive(type, ProtocolSerializer.Serialize(message));

        public void Receive(MessageType type, byte[] payload) => Deliver(new Envelope(type, 0, payload));

        public void Close(WebSocketCloseStatus status)
        {
            CloseStatus = status;
            Deliver(null);
        }

        public void Dispose() => Disposed = true;

        private void Deliver(Envelope envelope)
        {
            if (_receiving == null)
            {
                _incoming.Enqueue(envelope);
                return;
            }

            var receiving = _receiving;
            _receiving = null;
            receiving.TrySetResult(envelope);
        }
    }
}
