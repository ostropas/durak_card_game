using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Core.Timing;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Root.Tables
{
    public sealed class TableCatalog : IInitializable, IDisposable
    {
        public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

        private const string Tag = "Tables";

        private readonly ReactiveProperty<IReadOnlyList<CatalogTable>> _tables = new(Array.Empty<CatalogTable>());
        private readonly ReactiveProperty<bool> _isFailing = new();
        private readonly Subject<Unit> _reloads = new();
        private readonly IApiClient _api;
        private readonly IConnectionStatusModel _connection;
        private readonly TimeProvider _time;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public TableCatalog(IApiClient api, IConnectionStatusModel connection, TimeProvider time, ILogger logger, IScopeLifetime lifetime)
        {
            _api = api;
            _connection = connection;
            _time = time;
            _logger = logger;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<IReadOnlyList<CatalogTable>> Tables => _tables;
        public ReadOnlyReactiveProperty<bool> IsFailing => _isFailing;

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
            _tables.Dispose();
            _isFailing.Dispose();
            _reloads.Dispose();
        }

        public void Reload() => _reloads.OnNext(Unit.Default);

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
                Show((await _api.GetTablesAsync(cancellation)).Tables);
                return true;
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"The tables did not load: {exception.Message}");
                _isFailing.Value = true;
                return false;
            }
        }

        private void Show(IReadOnlyList<CatalogTable> tables)
        {
            _isFailing.Value = false;
            if (!tables.SequenceEqual(_tables.Value))
            {
                _tables.Value = tables;
            }
        }
    }
}
