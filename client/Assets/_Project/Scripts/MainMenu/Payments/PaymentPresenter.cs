using System;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using R3;

namespace Durak.Client.MainMenu.Payments
{
    public sealed class PaymentPresenter : IWindowPresenter
    {
        public const string Address = "Window_Payment";

        private readonly IPaymentView _view;
        private readonly PaymentService _payments;
        private readonly IWindowService _windows;
        private readonly ITexts _texts;

        public PaymentPresenter(IPaymentView view, PaymentService payments, IWindowService windows, ITexts texts)
        {
            _view = view;
            _payments = payments;
            _windows = windows;
            _texts = texts;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _payments.StateOrNull
                .Subscribe(this, static (state, presenter) => presenter.Show(state))
                .AddTo(untilClosed);

            _view.OkClicked
                .Subscribe(_windows, static (_, windows) => windows.Close<PaymentPresenter>())
                .AddTo(untilClosed);
        }

        private void Show(PaymentState state)
        {
            var amount = AmountFormat.Grouped(state.Crystals);
            var sum = _texts.Get(TextId.CrystalAmount, amount);
            var (title, shownSum, message) = state.Stage switch
            {
                PaymentStage.Checking => (TextId.TestPayment, sum, _texts.Get(TextId.CheckingPayment)),
                PaymentStage.Added => (TextId.CrystalsAdded, $"+{amount}", _texts.Get(TextId.CrystalsAreYours, amount)),
                PaymentStage.Saved => (TextId.PaymentSaved, sum, _texts.Get(TextId.PaymentSavedHint)),
                PaymentStage.Refused => (TextId.PaymentRefused, sum, _texts.Get(TextId.PaymentRefusedHint)),
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Stage, null)
            };
            _view.Show(state.Crystals, _texts.Get(title), shownSum, message);
            _view.SetClosable(state.Stage != PaymentStage.Checking);
        }
    }
}
