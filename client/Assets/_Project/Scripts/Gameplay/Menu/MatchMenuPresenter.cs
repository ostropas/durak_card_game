using Durak.Client.Gameplay.Leave;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Settings;
using Durak.Client.UI.Windows;
using R3;

namespace Durak.Client.Gameplay.Menu
{
    public sealed class MatchMenuPresenter : IWindowPresenter
    {
        public const string Address = "Window_MatchMenu";

        private readonly MatchMenuView _view;
        private readonly SettingsPresenter _settings;
        private readonly TableExit _exit;

        public MatchMenuPresenter(MatchMenuView view, ISettingsModel model, ISettingsService settings, TableExit exit)
        {
            _view = view;
            _settings = new SettingsPresenter(view.Settings, model, settings);
            _exit = exit;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _settings.Open(untilClosed);
            _view.MainMenuClicked
                .Subscribe(_exit, static (_, exit) => exit.LeaveOrAskFirst())
                .AddTo(untilClosed);
        }
    }
}
