using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Payments;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;
using static Durak.Client.Tests.EditMode.ShopGoods;

namespace Durak.Client.Tests.EditMode
{
    public sealed class PaymentTests
    {
        private static readonly StorePayment Paid = new(PaymentStore.Test, "proof 1");
        private static readonly StorePayment PaidEarlier = new(PaymentStore.Test, "proof 2");

        private ScopeLifetime _lifetime;
        private FakeConnectionStatus _connection;
        private FakeApiClient _api;
        private FakePaymentStore _store;
        private FakeWindowService _windows;
        private FakePaymentView _view;
        private FakeTimeProvider _time;
        private PaymentService _payments;
        private CompositeDisposable _untilClosed;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _api = new FakeApiClient();
            _store = new FakePaymentStore();
            _windows = new FakeWindowService();
            _view = new FakePaymentView();
            _time = new FakeTimeProvider();
            _payments = new PaymentService(_store, _api, _connection, _windows, TestRetries.On(_time), new Logger(new RecordingLogHandler()), _lifetime);
            _untilClosed = new CompositeDisposable();
        }

        [TearDown]
        public void TearDown()
        {
            _untilClosed.Dispose();
            _lifetime.Dispose();
            _payments.Dispose();
        }

        [Test]
        public void APayment_IsFinishedInTheStoreOnlyAfterTheServerTookIt()
        {
            Pay();
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid }));
            Assert.That(_store.Finished, Is.Empty);
            Assert.That(_view.Shown, Is.EqualTo((1200, Text(TextId.TestPayment), Text(TextId.CrystalAmount, "1\u00A0200"), Text(TextId.CheckingPayment))));
            Assert.That(_view.Closable, Is.False);

            _api.AcceptOrder();

            Assert.That(_store.Finished, Is.EqualTo(new[] { Paid }));
            Assert.That(_view.Shown, Is.EqualTo((1200, Text(TextId.CrystalsAdded), "+1\u00A0200", Text(TextId.CrystalsAreYours, "1\u00A0200"))));
            Assert.That(_view.Closable, Is.True);
        }

        [Test]
        public void APaymentCutOffByALostConnection_StaysUnfinishedAndIsSentWhenItIsBack()
        {
            _payments.Initialize();
            Pay();

            _connection.Value.Value = ConnectionStatus.Retrying;
            _api.LoseOrder();
            Assert.That(_store.Finished, Is.Empty);
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid }));
            Assert.That((_view.Shown.Title, _view.Shown.Message), Is.EqualTo((Text(TextId.PaymentSaved), Text(TextId.PaymentSavedHint))));

            _connection.Value.Value = ConnectionStatus.Connected;
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, Paid }));
            _api.AcceptOrder();
            Assert.That(_store.Finished, Is.EqualTo(new[] { Paid }));
        }

        [Test]
        public void APaymentWithoutAnAnswer_IsRepeatedWhileTheConnectionStaysUp()
        {
            _payments.Initialize();
            Pay();

            _api.LoseOrder();
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, Paid }));
            _api.LoseOrder();
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, Paid }));
            _time.Advance(TestRetries.FirstPause);
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, Paid, Paid }));
            _api.AcceptOrder();
            _time.Advance(2 * TestRetries.FirstPause);

            Assert.That(_store.Finished, Is.EqualTo(new[] { Paid }));
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, Paid, Paid }));
        }

        [Test]
        public void TheWindow_SaysWhatCameOfARepeat()
        {
            _payments.Initialize();
            Pay();
            _api.LoseOrder();
            _api.LoseOrder();
            Assert.That(_view.Shown.Title, Is.EqualTo(Text(TextId.PaymentSaved)));

            _time.Advance(TestRetries.FirstPause);
            _api.RefuseOrder();
            Assert.That(_view.Shown.Title, Is.EqualTo(Text(TextId.PaymentRefused)));

            _connection.Value.Value = ConnectionStatus.Retrying;
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.AcceptOrder();
            Assert.That(_view.Shown.Title, Is.EqualTo(Text(TextId.CrystalsAdded)));
        }

        [Test]
        public void AnotherPayment_DoesNotChangeTheWindow()
        {
            Pay();
            _store.Unfinished.Remove(Paid);
            _store.Unfinished.Add(PaidEarlier);

            _payments.Initialize();
            _api.AcceptOrder();

            Assert.That(_store.Finished, Is.EqualTo(new[] { PaidEarlier }));
            Assert.That(_view.Shown.Message, Is.EqualTo(Text(TextId.CheckingPayment)));
        }

        [Test]
        public void AFirstRequestThatRunsOutAfterTheRepeatWasAccepted_ChangesNothing()
        {
            _payments.Initialize();
            Pay();
            _connection.Value.Value = ConnectionStatus.Retrying;
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.AcceptOrder();
            Assert.That(_view.Shown.Title, Is.EqualTo(Text(TextId.CrystalsAdded)));

            _api.LoseOrder(0);

            Assert.That(_view.Shown.Title, Is.EqualTo(Text(TextId.CrystalsAdded)));
            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, Paid }));
        }

        [Test]
        public void ARefusedPayment_IsNotRepeatedWithTheUnansweredOnes()
        {
            _store.Unfinished.AddRange(new[] { Paid, PaidEarlier });
            _payments.Initialize();
            _api.RefuseOrder();
            _api.LoseOrder();

            _time.Advance(TestRetries.FirstPause);

            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, PaidEarlier, PaidEarlier }));
        }

        [Test]
        public void ARefusedPayment_IsNotFinished()
        {
            Pay();

            _api.RefuseOrder();

            Assert.That(_store.Finished, Is.Empty);
            Assert.That((_view.Shown.Title, _view.Shown.Message), Is.EqualTo((Text(TextId.PaymentRefused), Text(TextId.PaymentRefusedHint))));
        }

        [Test]
        public void ACancelledPayment_ChangesNothing()
        {
            var paying = _payments.PayAsync(LargePack);

            _store.Cancel();

            Assert.That(paying.Status.IsCompletedSuccessfully(), Is.True);
            Assert.That(_api.Payments, Is.Empty);
            Assert.That(_windows.Opened, Is.Empty);
        }

        [Test]
        public void TheMenu_SendsEveryPaymentLeftUnfinished()
        {
            _store.Unfinished.AddRange(new[] { Paid, PaidEarlier });

            _payments.Initialize();
            _api.RefuseOrder();
            _api.AcceptOrder();

            Assert.That(_api.Payments, Is.EqualTo(new[] { Paid, PaidEarlier }));
            Assert.That(_store.Finished, Is.EqualTo(new[] { PaidEarlier }));
            Assert.That(_windows.Opened, Is.Empty);
        }

        [Test]
        public void Ok_ClosesTheWindow()
        {
            Pay();
            _api.AcceptOrder();

            _view.Ok.OnNext(Unit.Default);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(PaymentPresenter) }));
        }

        private void Pay()
        {
            _payments.PayAsync(LargePack).Forget();
            _store.Pay(Paid);
            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(PaymentPresenter) }));
            new PaymentPresenter(_view, _payments, _windows, new FakeTexts()).Open(_untilClosed);
        }
    }
}
