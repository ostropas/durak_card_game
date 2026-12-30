using System;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Payments;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;
using static Durak.Client.Tests.EditMode.ShopGoods;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TestStoreTests
    {
        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");

        private string _path;
        private ScopeLifetime _lifetime;
        private SignedInPlayer _player;
        private FakeWindowService _windows;
        private FakeTestPaymentView _view;
        private TestStore _store;
        private CompositeDisposable _untilClosed;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            _lifetime = new ScopeLifetime();
            var client = new FakeRealtimeClient();
            _player = new SignedInPlayer(client, _lifetime);
            _player.Initialize();
            client.Receive(MessageType.Welcome, new Welcome(Player, null));
            _windows = new FakeWindowService();
            _view = new FakeTestPaymentView();
            _store = NewStore();
        }

        [TearDown]
        public void TearDown()
        {
            _untilClosed?.Dispose();
            _lifetime.Dispose();
            File.Delete(_path);
        }

        [TestCase(99, "€0.99")]
        [TestCase(1099, "€10.99")]
        [TestCase(500, "€5.00")]
        [TestCase(1005, "€10.05")]
        public void APrice_IsWrittenInEuros(int cents, string expected) =>
            Assert.That(_store.PriceOf(new ShopOffer("pack", Currency.Money, cents, 1, null)), Is.EqualTo(expected));

        [Test]
        public void TheWindow_NamesThePackAndItsPrice()
        {
            Ask(LargePack);

            Assert.That(_view.Shown, Is.EqualTo((1200, Text(TextId.CrystalAmount, "1\u00A0200"), Text(TextId.TestPaymentCosts, "€10.99"), "€10.99")));
        }

        [Test]
        public void Pay_MakesAProofForTheSignedInPlayer()
        {
            var paying = Ask(LargePack);

            _view.Pay.OnNext(Unit.Default);
            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(TestPaymentPresenter) }));
            _untilClosed.Dispose();

            var payment = paying.GetAwaiter().GetResult();
            Assert.That(payment.Store, Is.EqualTo(PaymentStore.Test));
            var proof = ApiJson.Read<TestPayment>(payment.Proof);
            Assert.That((proof.OfferId, proof.PlayerId), Is.EqualTo((LargePack.Id, Player)));
            Assert.That(proof.TransactionId, Is.Not.EqualTo(Guid.Empty));
        }

        [Test]
        public void TwoPayments_AreTwoTransactions()
        {
            var first = ApiJson.Read<TestPayment>(PayFor(SmallPack).Proof);
            var second = ApiJson.Read<TestPayment>(PayFor(SmallPack).Proof);

            Assert.That(second.TransactionId, Is.Not.EqualTo(first.TransactionId));
        }

        [Test]
        public void AWindowClosedWithoutPay_CancelsThePayment()
        {
            var paying = Ask(LargePack);

            _untilClosed.Dispose();

            Assert.That(paying.GetAwaiter().GetResult(), Is.Null);
            Assert.That(Unfinished(_store), Is.Empty);
        }

        [Test]
        public void AnUnfinishedPayment_OutlivesTheGameUntilItIsFinished()
        {
            var first = PayFor(SmallPack);
            var second = PayFor(LargePack);
            var afterARestart = NewStore();
            Assert.That(Unfinished(afterARestart), Is.EqualTo(new[] { first, second }));

            afterARestart.FinishAsync(first, CancellationToken.None).GetAwaiter().GetResult();
            afterARestart.FinishAsync(first, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(Unfinished(NewStore()), Is.EqualTo(new[] { second }));
        }

        [Test]
        public void ABrokenFile_HoldsNoPayments()
        {
            File.WriteAllText(_path, "[{\"store\":");

            Assert.That(Unfinished(_store), Is.Empty);
        }

        private StorePayment PayFor(ShopOffer pack)
        {
            var paying = Ask(pack);
            _view.Pay.OnNext(Unit.Default);
            _untilClosed.Dispose();
            return paying.GetAwaiter().GetResult();
        }

        private UniTask<StorePayment> Ask(ShopOffer pack)
        {
            var paying = _store.PayOrNullWhenCancelledAsync(pack, CancellationToken.None);
            Assert.That(_windows.Opened.Last(), Is.EqualTo(typeof(TestPaymentPresenter)));
            _untilClosed = new CompositeDisposable();
            new TestPaymentPresenter(_view, _store, _windows, new FakeTexts()).Open(_untilClosed);
            return paying;
        }

        private TestStore NewStore() => new(_path, _player, _windows, new Logger(new RecordingLogHandler()));

        private static StorePayment[] Unfinished(TestStore store) =>
            store.GetUnfinishedAsync(CancellationToken.None).GetAwaiter().GetResult().ToArray();
    }
}
