using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Player;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.MainMenu.Payments
{
    public sealed class TestStore : IPaymentStore
    {
        private readonly string _path;
        private readonly SignedInPlayer _player;
        private readonly IWindowService _windows;
        private readonly ILogger _logger;
        private UniTaskCompletionSource<bool> _answer;

        public TestStore(string path, SignedInPlayer player, IWindowService windows, ILogger logger)
        {
            _path = path;
            _player = player;
            _windows = windows;
            _logger = logger;
        }

        public ShopOffer AskedFor { get; private set; }

        public string PriceOf(ShopOffer offer) => $"€{offer.Price / 100}.{offer.Price % 100:00}";

        public async UniTask<StorePayment> PayOrNullWhenCancelledAsync(ShopOffer offer, CancellationToken cancellation)
        {
            AskedFor = offer;
            _answer = new UniTaskCompletionSource<bool>();
            await _windows.OpenAsync<TestPaymentPresenter>(cancellation);
            if (!await _answer.Task.AttachExternalCancellation(cancellation))
            {
                return null;
            }

            var proof = new TestPayment(Guid.NewGuid(), offer.Id, _player.IdOrNull.Value);
            var payment = new StorePayment(PaymentStore.Test, ApiJson.Write(proof));
            Save(Load().Append(payment));
            return payment;
        }

        public void Answer(bool pays) => _answer.TrySetResult(pays);

        public UniTask<IReadOnlyList<StorePayment>> GetUnfinishedAsync(CancellationToken cancellation) => UniTask.FromResult(Load());

        public UniTask FinishAsync(StorePayment payment, CancellationToken cancellation)
        {
            Save(Load().Where(unfinished => unfinished != payment));
            return UniTask.CompletedTask;
        }

        private IReadOnlyList<StorePayment> Load()
        {
            if (!File.Exists(_path))
            {
                return Array.Empty<StorePayment>();
            }

            try
            {
                return ApiJson.Read<StorePayment[]>(File.ReadAllText(_path)) ?? Array.Empty<StorePayment>();
            }
            catch (Exception exception)
            {
                _logger.LogWarning(nameof(TestStore), $"The unfinished payments cannot be read: {exception.Message}");
                return Array.Empty<StorePayment>();
            }
        }

        private void Save(IEnumerable<StorePayment> unfinished) => File.WriteAllText(_path, ApiJson.Write(unfinished.ToArray()));
    }
}
