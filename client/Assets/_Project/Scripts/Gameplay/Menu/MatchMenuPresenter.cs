using Durak.Client.Gameplay.Leave;
using Durak.Client.Infrastructure.Localization;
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

        public MatchMenuPresenter(
            MatchMenuView view,
            ISettingsModel model,
            ISettingsService settings,
            ITexts texts,
            ILanguageService languages,
            TableExit exit)
        {
            _view = view;
            _settings = new SettingsPresenter(view.Settings, model, settings, texts, languages);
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
