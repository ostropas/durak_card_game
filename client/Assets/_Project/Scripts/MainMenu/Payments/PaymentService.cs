using System;
using System.Collections.Generic;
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
        private readonly Subject<Unit> _leftUnanswered = new();
        private readonly IPaymentStore _store;
        private readonly IApiClient _api;
        private readonly IConnectionStatusModel _connection;
        private readonly IWindowService _windows;
        private readonly Retries _retries;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public PaymentService(
            IPaymentStore store,
            IApiClient api,
            IConnectionStatusModel connection,
            IWindowService windows,
            Retries retries,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _store = store;
            _api = api;
            _connection = connection;
            _windows = windows;
            _retries = retries;
            _logger = logger;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<PaymentState> StateOrNull => _stateOrNull;

        public void Initialize() =>
            _connection.Status
                .Select(static status => status == ConnectionStatus.Connected)
                .DistinctUntilChanged()
                .CombineLatest(_leftUnanswered.Prepend(Unit.Default), static (isConnected, _) => isConnected)
                .SubscribeAwait(
                    async (isConnected, cancellation) =>
                    {
                        if (isConnected)
                        {
                            await SendUntilAnsweredAsync(cancellation);
                        }
                    },
                    AwaitOperation.Switch)
                .AddTo(_lifetime);

        public void Dispose()
        {
            _stateOrNull.Dispose();
            _leftUnanswered.Dispose();
        }

        public async UniTask PayAsync(ShopOffer pack)
        {
            try
            {
                if (await _store.PayOrNullWhenCancelledAsync(pack, _lifetime.Token) is not { } payment)
                {
                    return;
                }

                _stateOrNull.Value = new PaymentState(payment, PaymentStage.Checking, pack.Crystals.Value);
                SendNewAsync(payment).Forget();
                await _windows.OpenAsync<PaymentPresenter>(_lifetime.Token);
            }
            catch (Exception exception) when (!_lifetime.Token.IsCancellationRequested)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTaskVoid SendNewAsync(StorePayment payment)
        {
            if (await SendAsync(payment, _lifetime.Token) == PaymentStage.Saved)
            {
                _leftUnanswered.OnNext(Unit.Default);
            }
        }

        private async UniTask SendUntilAnsweredAsync(CancellationToken cancellation)
        {
            var unanswered = await _store.GetUnfinishedAsync(cancellation);
            await _retries.UntilDoneAsync(
                async attempt =>
                {
                    unanswered = await SendAsync(unanswered, attempt);
                    return unanswered.Count == 0;
                },
                cancellation);
        }

        private async UniTask<IReadOnlyList<StorePayment>> SendAsync(IReadOnlyList<StorePayment> payments, CancellationToken cancellation)
        {
            var unanswered = new List<StorePayment>();
            foreach (var payment in payments)
            {
                if (await SendAsync(payment, cancellation) == PaymentStage.Saved)
                {
                    unanswered.Add(payment);
                }
            }

            return unanswered;
        }

        private async UniTask<PaymentStage> SendAsync(StorePayment payment, CancellationToken cancellation)
        {
            var stage = await PostAsync(payment, cancellation);
            if (_stateOrNull.Value is { } shown && shown.Payment == payment && shown.Stage != PaymentStage.Added)
            {
                _stateOrNull.Value = new PaymentState(payment, stage, shown.Crystals);
            }

            return stage;
        }

        private async UniTask<PaymentStage> PostAsync(StorePayment payment, CancellationToken cancellation)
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
