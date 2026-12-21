using Durak.Client.Core.Lifetime;
using Durak.Client.UI.Widgets;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Navigation
{
    public sealed class TabBarPresenter : IInitializable
    {
        private readonly ITabBarView _view;
        private readonly MainMenuNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public TabBarPresenter(ITabBarView view, MainMenuNavigation navigation, IScopeLifetime lifetime)
        {
            _view = view;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _navigation.CurrentTab
                .Subscribe(_view, static (tab, view) => view.Select((int)tab))
                .AddTo(_lifetime);

            _view.TabClicked
                .Subscribe(_navigation, static (index, navigation) => navigation.Open((MainMenuTab)index))
                .AddTo(_lifetime);
        }
    }
}
