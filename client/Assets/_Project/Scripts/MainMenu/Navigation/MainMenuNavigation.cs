using System;
using R3;

namespace Durak.Client.MainMenu.Navigation
{
    public sealed class MainMenuNavigation : IDisposable
    {
        private readonly ReactiveProperty<MainMenuTab> _currentTab = new(MainMenuTab.Home);
        private readonly Subject<Unit> _crystalsOpened = new();

        public ReadOnlyReactiveProperty<MainMenuTab> CurrentTab => _currentTab;

        public Observable<Unit> CrystalsOpened => _crystalsOpened;

        public void Open(MainMenuTab tab) => _currentTab.Value = tab;

        public void OpenCrystals()
        {
            Open(MainMenuTab.Shop);
            _crystalsOpened.OnNext(Unit.Default);
        }

        public void Dispose()
        {
            _currentTab.Dispose();
            _crystalsOpened.Dispose();
        }
    }
}
