using System.IO;
using Durak.Client.Infrastructure.Mvp;
using Durak.Client.MainMenu.Cheats;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Events;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Payments;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Profile;
using Durak.Client.MainMenu.Return;
using Durak.Client.MainMenu.Search;
using Durak.Client.MainMenu.Shop;
using Durak.Client.MainMenu.Tutorial;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.Root.Looks;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Search;
using Durak.Client.UI.Settings;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using UnityEngine;
using VContainer;
using VContainer.Unity;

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
            HomeView home,
            EventsView events,
            EventLooks eventLooks,
            ShopView shop,
            LookPictures lookPictures,
            FeltView felt,
            SearchView search,
            TutorialInviteView tutorial,
            RectTransform windows)
        {
            builder.Register<MainMenuNavigation>(Lifetime.Singleton);
            builder.Register<TableAccess>(Lifetime.Singleton);
            builder.RegisterInstance(eventLooks);
            builder.RegisterInstance(lookPictures);
            builder.RegisterEntryPoint<OpponentSearch>().AsSelf();
            builder.RegisterWindowService(windows);
            builder.RegisterSettingsWindow();
            builder.RegisterWindow<IProfileView, ProfileView, ProfilePresenter>(ProfilePresenter.Address);
            builder.RegisterWindow<CheatsView, CheatsView, CheatsPresenter>(CheatsPresenter.Address);
            builder.RegisterWindow<IReturnToMatchView, ReturnToMatchView, ReturnToMatchPresenter>(ReturnToMatchPresenter.Address);
            builder.RegisterEntryPoint<ReturnToMatchOpener>();
            builder.Register<LookSelection>(Lifetime.Singleton);
            builder.RegisterEntryPoint<ShopService>().AsSelf();
            builder.RegisterWindow<ILookView, LookView, LookPresenter>(LookPresenter.Address);
            builder.InstallPayments();

            builder.RegisterViewPresenter<IHeaderView, HeaderView, HeaderPresenter>(header);
            builder.RegisterViewPresenter<IWalletView, WalletView, WalletPresenter>(wallet);
            builder.RegisterViewPresenter<ITabBarView, TabBar, TabBarPresenter>(tabBar);
            builder.RegisterViewPresenter<IContentView, ContentView, ContentPresenter>(content);
            builder.RegisterViewPresenter<IHomeView, HomeView, HomePresenter>(home);
            builder.RegisterViewPresenter<IEventsView, EventsView, EventsPresenter>(events);
            builder.RegisterViewPresenter<IShopView, ShopView, ShopPresenter>(shop);
            builder.RegisterViewPresenter<ISearchView, SearchView, SearchPresenter>(search);
            builder.RegisterViewPresenter<ITutorialInviteView, TutorialInviteView, TutorialInvitePresenter>(tutorial);
            builder.RegisterViewPresenter<FeltView, FeltView, FeltPresenter>(felt);
        }

        private static void InstallPayments(this IContainerBuilder builder)
        {
            builder.Register<TestStore>(Lifetime.Singleton)
                .AsSelf()
                .As<IPaymentStore>()
                .WithParameter(Path.Combine(Application.persistentDataPath, "test_payments.json"));
            builder.RegisterWindow<ITestPaymentView, TestPaymentView, TestPaymentPresenter>(TestPaymentPresenter.Address);
            builder.RegisterEntryPoint<PaymentService>().AsSelf();
            builder.RegisterWindow<IPaymentView, PaymentView, PaymentPresenter>(PaymentPresenter.Address);
        }
    }
}
