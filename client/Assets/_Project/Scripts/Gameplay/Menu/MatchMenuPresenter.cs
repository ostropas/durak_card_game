using Durak.Client.Gameplay.Leave;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.Root.Tutorial;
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
        private readonly TutorialModel _tutorial;

        public MatchMenuPresenter(
            MatchMenuView view,
            ISettingsModel model,
            ISettingsService settings,
            ITexts texts,
            ILanguageService languages,
            TableExit exit,
            TutorialModel tutorial)
        {
            _view = view;
            _settings = new SettingsPresenter(view.Settings, model, settings, texts, languages);
            _exit = exit;
            _tutorial = tutorial;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _settings.Open(untilClosed);
            _view.MainMenuClicked
                .Subscribe(_exit, static (_, exit) => exit.LeaveOrAskFirst())
                .AddTo(untilClosed);
            _tutorial.IsRunning
                .Subscribe(_view, static (isTutorial, view) => view.SetMainMenuShown(!isTutorial))
                .AddTo(untilClosed);
        }
    }
}
