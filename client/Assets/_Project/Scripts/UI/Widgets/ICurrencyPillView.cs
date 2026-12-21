using R3;

namespace Durak.Client.UI.Widgets
{
    public interface ICurrencyPillView
    {
        Observable<Unit> AddClicked { get; }

        void SetAmount(long amount);
    }
}
