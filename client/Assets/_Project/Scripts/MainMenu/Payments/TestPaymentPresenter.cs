using Durak.Client.Infrastructure.Localization;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using R3;

namespace Durak.Client.MainMenu.Payments
{
    public sealed class TestPaymentPresenter : IWindowPresenter
    {
        public const string Address = "Window_TestPayment";

        private readonly ITestPaymentView _view;
        private readonly TestStore _store;
        private readonly IWindowService _windows;
        private readonly ITexts _texts;

        public TestPaymentPresenter(ITestPaymentView view, TestStore store, IWindowService windows, ITexts texts)
        {
            _view = view;
            _store = store;
            _windows = windows;
            _texts = texts;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            var crystals = _store.AskedFor.Crystals.Value;
            var price = _store.PriceOf(_store.AskedFor);
            _view.Show(
                crystals,
                _texts.Get(TextId.CrystalAmount, AmountFormat.Grouped(crystals)),
                _texts.Get(TextId.TestPaymentCosts, price),
                price);

            var pays = false;
            _view.PayClicked
                .Subscribe(_ => pays = true)
                .AddTo(untilClosed);

            _view.PayClicked.Merge(_view.CancelClicked)
                .Subscribe(_windows, static (_, windows) => windows.Close<TestPaymentPresenter>())
                .AddTo(untilClosed);

            Disposable.Create(() => _store.Answer(pays)).AddTo(untilClosed);
        }
    }
}
