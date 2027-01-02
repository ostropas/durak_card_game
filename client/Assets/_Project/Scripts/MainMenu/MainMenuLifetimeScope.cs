using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Events;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Search;
using Durak.Client.MainMenu.Shop;
using Durak.Client.MainMenu.Tutorial;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Search;
using Durak.Client.UI.Widgets;
using UnityEngine;
using VContainer;

namespace Durak.Client.MainMenu
{
    public sealed class MainMenuLifetimeScope : SceneLifetimeScope
    {
        [SerializeField] private HeaderView _header;
        [SerializeField] private WalletView _wallet;
        [SerializeField] private TabBar _tabBar;
        [SerializeField] private ContentView _content;
        [SerializeField] private HomeView _home;
        [SerializeField] private EventsView _events;
        [SerializeField] private EventLooks _eventLooks;
        [SerializeField] private ShopView _shop;
        [SerializeField] private LookPictures _lookPictures;
        [SerializeField] private FeltView _felt;
        [SerializeField] private SearchView _search;
        [SerializeField] private TutorialInviteView _tutorial;
        [SerializeField] private RectTransform _windows;

        protected override void ConfigureScene(IContainerBuilder builder) =>
            builder.InstallMainMenu(_header, _wallet, _tabBar, _content, _home, _events, _eventLooks, _shop, _lookPictures, _felt, _search, _tutorial, _windows);
    }
}
