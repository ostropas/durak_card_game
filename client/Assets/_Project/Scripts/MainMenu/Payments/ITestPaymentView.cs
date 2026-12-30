using R3;

namespace Durak.Client.MainMenu.Payments
{
    public interface ITestPaymentView
    {
        Observable<Unit> PayClicked { get; }
        Observable<Unit> CancelClicked { get; }

        void Show(int crystals, string sum, string costs, string price);
    }
}
