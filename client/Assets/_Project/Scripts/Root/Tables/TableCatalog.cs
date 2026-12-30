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

        private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

        private readonly ReactiveProperty<IReadOnlyList<CatalogTable>> _tables = new(Array.Empty<CatalogTable>());
        private readonly ReactiveProperty<IReadOnlyList<RunningEvent>> _eventsByEnd = new(Array.Empty<RunningEvent>());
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

        public ReadOnlyReactiveProperty<IReadOnlyList<RunningEvent>> EventsByEnd => _eventsByEnd;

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
                            await KeepLoadedAsync(cancellation);
                        }
                    },
                    AwaitOperation.Switch)
                .AddTo(_lifetime);

        public void Dispose()
        {
            _tables.Dispose();
            _eventsByEnd.Dispose();
            _isFailing.Dispose();
            _reloads.Dispose();
        }

        public void Reload() => _reloads.OnNext(Unit.Default);

        private async UniTask KeepLoadedAsync(CancellationToken cancellation)
        {
            await LoadUntilAnsweredAsync(cancellation);
            while (_eventsByEnd.Value.Count > 0)
            {
                await WaitForTheEndAsync(_eventsByEnd.Value[0], cancellation);
                await LoadUntilAnsweredAsync(cancellation);
            }
        }

        // A timer of UnityTimeProvider adds up the frames in a float, so one long wait would drift by seconds.
        private async UniTask WaitForTheEndAsync(RunningEvent running, CancellationToken cancellation)
        {
            while (running.TimeLeft(_time) is var left && left > TimeSpan.Zero)
            {
                await _time.DelayAsync(left < LongestWait ? left : LongestWait, cancellation);
            }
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
                Show(await _api.GetTablesAsync(cancellation));
                return true;
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"The tables did not load: {exception.Message}");
                _isFailing.Value = true;
                return false;
            }
        }

        private void Show(TablesResponse answer)
        {
            var answeredAt = _time.GetTimestamp();
            _isFailing.Value = false;
            if (!answer.Tables.SequenceEqual(_tables.Value))
            {
                _tables.Value = answer.Tables;
            }

            _eventsByEnd.Value = answer.Events.Select(running => new RunningEvent(running, answeredAt)).ToArray();
        }
    }
}
