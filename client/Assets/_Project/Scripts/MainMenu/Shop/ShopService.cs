using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Core.Timing;
using Durak.Client.Infrastructure.Network;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Shop
{
    public sealed class ShopService : IInitializable, IDisposable
    {
        public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

        private const string Tag = "Shop";

        private readonly ReactiveProperty<ShopContent> _contentOrNull = new();
        private readonly ReactiveProperty<bool> _isFailing = new();
        private readonly ReactiveProperty<bool> _isRequesting = new();
        private readonly Subject<Unit> _reloads = new();
        private readonly IApiClient _api;
        private readonly IConnectionStatusModel _connection;
        private readonly LookPictures _pictures;
        private readonly TimeProvider _time;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public ShopService(
            IApiClient api,
            IConnectionStatusModel connection,
            LookPictures pictures,
            TimeProvider time,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _api = api;
            _connection = connection;
            _pictures = pictures;
            _time = time;
            _logger = logger;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<ShopContent> ContentOrNull => _contentOrNull;

        public ReadOnlyReactiveProperty<bool> IsFailing => _isFailing;

        public ReadOnlyReactiveProperty<bool> IsRequesting => _isRequesting;

        public void Initialize() =>
            _connection.Status
                .Select(static status => status == ConnectionStatus.Connected)
                .DistinctUntilChanged()
                .CombineLatest(_reloads.Prepend(Unit.Default), static (isConnected, _) => isConnected)
                .SubscribeAwait(
                    async (isConnected, cancellation) =>
                    {
                        if (isConnected)
                        {
                            await LoadUntilAnsweredAsync(cancellation);
                        }
                    },
                    AwaitOperation.Switch)
                .AddTo(_lifetime);

        public void Dispose()
        {
            _contentOrNull.Dispose();
            _isFailing.Dispose();
            _isRequesting.Dispose();
            _reloads.Dispose();
        }

        public void Reload() => _reloads.OnNext(Unit.Default);

        public UniTask<bool> TryBuyAsync(ShopOffer offer) => TryRequestAsync(_api.PostPurchaseAsync(new ShopPurchase(offer.Id), _lifetime.Token));

        public UniTask<bool> TryUseAsync(LookId look) => TryRequestAsync(_api.PutLookAsync(new ChosenLook(look), _lifetime.Token));

        // The request outlives the window that made it. What came of it, a refusal included, is in the shop that is loaded after it;
        // false says that there was no answer.
        private async UniTask<bool> TryRequestAsync(UniTask request)
        {
            _isRequesting.Value = true;
            try
            {
                await request;
            }
            catch (ApiRefusalException refusal)
            {
                _logger.LogWarning(Tag, $"The server refused: {refusal.Message}");
            }
            catch (Exception exception) when (!_lifetime.Token.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"The server did not answer: {exception.Message}");
                _isRequesting.Value = false;
                return false;
            }

            await ReloadAsync();
            _isRequesting.Value = false;
            return true;
        }

        private async UniTask ReloadAsync()
        {
            var loaded = new UniTaskCompletionSource();
            using var nextContent = _contentOrNull.Skip(1).Subscribe(loaded, static (_, loaded) => loaded.TrySetResult());
            Reload();
            await loaded.Task.AttachExternalCancellation(_lifetime.Token);
        }

        private async UniTask LoadUntilAnsweredAsync(CancellationToken cancellation)
        {
            while (!await TryLoadAsync(cancellation))
            {
                await _time.DelayAsync(RetryDelay, cancellation);
            }
        }

        private async UniTask<bool> TryLoadAsync(CancellationToken cancellation)
        {
            try
            {
                var answer = await _api.GetShopAsync(cancellation);
                _isFailing.Value = false;
                _contentOrNull.Value = new ShopContent(answer, _pictures);
                return true;
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"The shop did not load: {exception.Message}");
                _isFailing.Value = true;
                return false;
            }
        }
    }
}
