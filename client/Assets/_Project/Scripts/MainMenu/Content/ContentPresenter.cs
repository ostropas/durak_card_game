using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.MainMenu.Navigation;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Content
{
    public sealed class ContentPresenter : IInitializable
    {
        private readonly IContentView _view;
        private readonly MainMenuNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public ContentPresenter(IContentView view, MainMenuNavigation navigation, IScopeLifetime lifetime)
        {
            _view = view;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _navigation.CurrentTab
                .Subscribe(_view, static (tab, view) => Show(tab, view))
                .AddTo(_lifetime);

        private static void Show(MainMenuTab tab, IContentView view)
        {
            switch (tab)
            {
                case MainMenuTab.Events:
                    view.ShowEvents();
                    break;
                case MainMenuTab.Home:
                    view.ShowHome();
                    break;
                case MainMenuTab.Shop:
                    view.ShowShop();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(tab), tab, null);
            }
        }
    }
}
