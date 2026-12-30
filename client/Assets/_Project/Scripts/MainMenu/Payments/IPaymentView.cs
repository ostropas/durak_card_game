using R3;

namespace Durak.Client.MainMenu.Payments
{
    public interface IPaymentView
    {
        Observable<Unit> OkClicked { get; }

        void Show(int crystals, string title, string sum, string message);
        void SetClosable(bool closable);
    }
}
