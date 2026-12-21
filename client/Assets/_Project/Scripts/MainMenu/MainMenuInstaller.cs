using Durak.Client.Infrastructure.Mvp;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.UI.Widgets;
using VContainer;

namespace Durak.Client.MainMenu
{
    public static class MainMenuInstaller
    {
        public static void InstallMainMenu(
            this IContainerBuilder builder,
            HeaderView header,
            WalletView wallet,
            TabBar tabBar,
            ContentView content,
            HomeView home)
        {
            builder.Register<MainMenuNavigation>(Lifetime.Singleton);

            builder.RegisterViewPresenter<IHeaderView, HeaderView, HeaderPresenter>(header);
            builder.RegisterViewPresenter<IWalletView, WalletView, WalletPresenter>(wallet);
            builder.RegisterViewPresenter<ITabBarView, TabBar, TabBarPresenter>(tabBar);
            builder.RegisterViewPresenter<IContentView, ContentView, ContentPresenter>(content);
            builder.RegisterViewPresenter<IHomeView, HomeView, HomePresenter>(home);
        }
    }
}
