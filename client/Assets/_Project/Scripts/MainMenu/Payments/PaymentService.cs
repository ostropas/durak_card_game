using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Payments
{
    public sealed class PaymentService : IInitializable, IDisposable
    {
        private const string Tag = "Payments";

        private readonly ReactiveProperty<PaymentState> _stateOrNull = new();
        private readonly IPaymentStore _store;
        private readonly IApiClient _api;
        private readonly IConnectionStatusModel _connection;
        private readonly IWindowService _windows;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public PaymentService(
            IPaymentStore store,
            IApiClient api,
            IConnectionStatusModel connection,
            IWindowService windows,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _store = store;
            _api = api;
            _connection = connection;
            _windows = windows;
            _logger = logger;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<PaymentState> StateOrNull => _stateOrNull;

        public void Initialize() =>
            _connection.Status
                .Select(static status => status == ConnectionStatus.Connected)
                .DistinctUntilChanged()
                .SubscribeAwait(
                    async (isConnected, cancellation) =>
                    {
                        if (isConnected)
                        {
                            await SendUnfinishedAsync(cancellation);
                        }
                    },
                    AwaitOperation.Switch)
                .AddTo(_lifetime);

        public void Dispose() => _stateOrNull.Dispose();

        public async UniTask PayAsync(ShopOffer pack)
        {
            try
            {
                if (await _store.PayOrNullWhenCancelledAsync(pack, _lifetime.Token) is not { } payment)
                {
                    return;
                }

                var crystals = pack.Crystals.Value;
                _stateOrNull.Value = new PaymentState(PaymentStage.Checking, crystals);
                var windowOpens = _windows.OpenAsync<PaymentPresenter>(_lifetime.Token);
                _stateOrNull.Value = new PaymentState(await SendAsync(payment, _lifetime.Token), crystals);
                await windowOpens;
            }
            catch (Exception exception) when (!_lifetime.Token.IsCancellationRequested)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTask SendUnfinishedAsync(CancellationToken cancellation)
        {
            foreach (var payment in await _store.GetUnfinishedAsync(cancellation))
            {
                await SendAsync(payment, cancellation);
            }
        }

        private async UniTask<PaymentStage> SendAsync(StorePayment payment, CancellationToken cancellation)
        {
            try
            {
                await _api.PostPaymentAsync(payment, cancellation);
                await _store.FinishAsync(payment, cancellation);
                return PaymentStage.Added;
            }
            catch (ApiRefusalException refusal)
            {
                _logger.LogWarning(Tag, $"The server does not accept the payment: {refusal.Message}");
                return PaymentStage.Refused;
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"The payment is not finished: {exception.Message}");
                return PaymentStage.Saved;
            }
        }
    }
}
