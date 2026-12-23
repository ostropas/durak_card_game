using Durak.Client.Infrastructure.Settings;
using Durak.Client.Root.Navigation;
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
        private readonly ISceneNavigation _navigation;

        public MatchMenuPresenter(MatchMenuView view, ISettingsModel model, ISettingsService settings, ISceneNavigation navigation)
        {
            _view = view;
            _settings = new SettingsPresenter(view.Settings, model, settings);
            _navigation = navigation;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _settings.Open(untilClosed);
            _view.MainMenuClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenMainMenu())
                .AddTo(untilClosed);
        }
    }
}
