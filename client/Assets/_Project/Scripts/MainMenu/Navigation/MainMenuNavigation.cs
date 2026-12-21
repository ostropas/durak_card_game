using System;
using R3;

namespace Durak.Client.MainMenu.Navigation
{
    public sealed class MainMenuNavigation : IDisposable
    {
        private readonly ReactiveProperty<MainMenuTab> _currentTab = new(MainMenuTab.Home);

        public ReadOnlyReactiveProperty<MainMenuTab> CurrentTab => _currentTab;

        public void Open(MainMenuTab tab) => _currentTab.Value = tab;

        public void Dispose() => _currentTab.Dispose();
    }
}
