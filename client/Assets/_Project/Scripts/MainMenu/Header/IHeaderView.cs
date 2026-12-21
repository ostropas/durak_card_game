using Durak.Client.UI.Widgets;
using R3;

namespace Durak.Client.MainMenu.Header
{
    public interface IHeaderView
    {
        IPlayerHeaderView Player { get; }
        Observable<Unit> ChatClicked { get; }
        Observable<Unit> SettingsClicked { get; }
    }
}
