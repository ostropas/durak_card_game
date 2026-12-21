using R3;

namespace Durak.Client.UI.Windows
{
    public interface IWindowPresenter
    {
        void Open(CompositeDisposable untilClosed);
    }
}
