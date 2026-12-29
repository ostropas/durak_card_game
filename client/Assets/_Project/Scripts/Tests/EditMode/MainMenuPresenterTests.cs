using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Search;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.Root.Player;
using Durak.Client.UI.Settings;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MainMenuPresenterTests
    {
        private ScopeLifetime _lifetime;
        private MainMenuNavigation _navigation;
        private FakeProfileModel _profile;
        private FakeWalletModel _wallet;
        private FakeConnectionStatus _connection;
        private FakeWindowService _windows;
        private FakeSceneNavigation _scenes;
        private FakeRealtimeClient _client;
        private OpponentSearch _search;
        private FakeTexts _texts;
        private RecordingLogHandler _log;
        private Logger _logger;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _navigation = new MainMenuNavigation();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", 7, 0.25f, 1480));
            _wallet = new FakeWalletModel(2350);
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _windows = new FakeWindowService();
            _scenes = new FakeSceneNavigation();
            _client = new FakeRealtimeClient();
            _search = new OpponentSearch(_client, _connection, _scenes, new FakeTimeProvider(), _lifetime);
            _texts = new FakeTexts();
            _log = new RecordingLogHandler();
            _logger = new Logger(_log);
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _search.Dispose();
            _navigation.Dispose();
        }

        [Test]
        public void Header_ShowsTheProfileOnInitialize()
        {
            var view = new FakeHeaderView();

            new HeaderPresenter(view, _profile, _windows, _texts, _logger, _lifetime).Initialize();

            Assert.That(view.PlayerView.Name, Is.EqualTo("Alice"));
            Assert.That(view.PlayerView.Level, Is.EqualTo(Text(TextId.PlayerLevel, 7)));
            Assert.That(view.PlayerView.Progress, Is.EqualTo(0.25f));
        }

        [Test]
        public void Header_FollowsProfileChanges()
        {
            var view = new FakeHeaderView();
            new HeaderPresenter(view, _profile, _windows, _texts, _logger, _lifetime).Initialize();

            _profile.Value.Value = new PlayerProfile("Bob", 8, 0.5f, 1500);

            Assert.That(view.PlayerView.Name, Is.EqualTo("Bob"));
            Assert.That(view.PlayerView.Level, Is.EqualTo(Text(TextId.PlayerLevel, 8)));
            Assert.That(view.PlayerView.Progress, Is.EqualTo(0.5f));
        }

        [Test]
        public void Header_ChatTapIsLoggedAndSettingsTapOpensTheSettingsWindow()
        {
            var view = new FakeHeaderView();
            new HeaderPresenter(view, _profile, _windows, _texts, _logger, _lifetime).Initialize();

            view.Chat.OnNext(Unit.Default);
            Assert.That(_log.Messages, Has.Count.EqualTo(1));
            Assert.That(_log.Messages[0], Does.StartWith(nameof(HeaderPresenter)));
            view.Settings.OnNext(Unit.Default);

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(SettingsPresenter) }));
            Assert.That(_log.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public void Header_FailedSettingsOpen_IsLogged()
        {
            var view = new FakeHeaderView();
            _windows.Failure = new InvalidOperationException("Window_Settings is missing");
            new HeaderPresenter(view, _profile, _windows, _texts, _logger, _lifetime).Initialize();

            view.Settings.OnNext(Unit.Default);

            Assert.That(_log.Messages, Is.EqualTo(new[] { "Window_Settings is missing" }));
        }

        [Test]
        public void Wallet_ShowsRatingAsPointsAndCoinsAsGoldOnInitialize()
        {
            var view = new FakeWalletView();

            new WalletPresenter(view, _profile, _wallet, _navigation, _lifetime).Initialize();

            Assert.That(view.PointsView.Amount, Is.EqualTo(1480));
            Assert.That(view.GoldView.Amount, Is.EqualTo(2350));
        }

        [Test]
        public void Wallet_FollowsRatingAndCoinChanges()
        {
            var view = new FakeWalletView();
            new WalletPresenter(view, _profile, _wallet, _navigation, _lifetime).Initialize();

            _profile.Value.Value = new PlayerProfile("Alice", 7, 0.25f, 1510);
            _wallet.Value.Value = 2400;

            Assert.That(view.PointsView.Amount, Is.EqualTo(1510));
            Assert.That(view.GoldView.Amount, Is.EqualTo(2400));
        }

        [Test]
        public void Wallet_AddGold_OpensTheShop()
        {
            var view = new FakeWalletView();
            new WalletPresenter(view, _profile, _wallet, _navigation, _lifetime).Initialize();

            view.GoldView.Add.OnNext(Unit.Default);

            Assert.That(_navigation.CurrentTab.CurrentValue, Is.EqualTo(MainMenuTab.Shop));
        }

        [Test]
        public void TabBar_SelectsTheCurrentTabAndOpensTheTappedOne()
        {
            var view = new FakeTabBarView();
            _navigation.Open(MainMenuTab.Tournaments);
            new TabBarPresenter(view, _navigation, _lifetime).Initialize();
            Assert.That(view.Selected, Is.EqualTo((int)MainMenuTab.Tournaments));

            view.Clicks.OnNext((int)MainMenuTab.Leaderboard);

            Assert.That(_navigation.CurrentTab.CurrentValue, Is.EqualTo(MainMenuTab.Leaderboard));
            Assert.That(view.Selected, Is.EqualTo((int)MainMenuTab.Leaderboard));
        }

        [Test]
        public void Content_ShowsHomeOnlyOnTheHomeTab()
        {
            var view = new FakeContentView();
            new ContentPresenter(view, _navigation, _lifetime).Initialize();

            _navigation.Open(MainMenuTab.Shop);
            _navigation.Open(MainMenuTab.Home);

            Assert.That(view.Shown, Is.EqualTo(new[] { "Home", "Placeholder", "Home" }));
        }

        [Test]
        public void Home_PlaysItsOpeningOnce()
        {
            var view = new FakeHomeView();

            new HomePresenter(view, _connection, _search, _texts, _logger, _lifetime).Initialize();
            _connection.Value.Value = ConnectionStatus.Connecting;

            Assert.That(view.Openings, Is.EqualTo(1));
        }

        [Test]
        public void Home_QuickMatchLooksForAnOpponentAndChangeRulesIsLogged()
        {
            var view = new FakeHomeView();
            new HomePresenter(view, _connection, _search, _texts, _logger, _lifetime).Initialize();

            view.QuickMatch.OnNext(Unit.Default);
            Assert.That(_search.Stage.CurrentValue, Is.EqualTo(SearchStage.Looking));
            Assert.That(_scenes.Opened, Is.Empty);
            view.ChangeRules.OnNext(Unit.Default);

            Assert.That(_log.Messages, Has.Count.EqualTo(1));
            Assert.That(_log.Messages, Has.All.StartWith(nameof(HomePresenter)));
        }

        [Test]
        public void Home_QuickMatchIsAvailableOnlyWhileConnected()
        {
            var view = new FakeHomeView();
            new HomePresenter(view, _connection, _search, _texts, _logger, _lifetime).Initialize();
            var rules = view.Caption;
            Assert.That(view.QuickMatchAvailable, Is.True);

            foreach (ConnectionStatus status in Enum.GetValues(typeof(ConnectionStatus)))
            {
                _connection.Value.Value = status;

                Assert.That(view.QuickMatchAvailable, Is.EqualTo(status == ConnectionStatus.Connected), status.ToString());
                Assert.That(view.Caption, status == ConnectionStatus.Connected ? Is.EqualTo(rules) : Is.Not.EqualTo(rules), status.ToString());
            }
        }

        [Test]
        public void HeaderAndHome_FollowALanguageSwitch()
        {
            var header = new FakeHeaderView();
            var home = new FakeHomeView();
            new HeaderPresenter(header, _profile, _windows, _texts, _logger, _lifetime).Initialize();
            new HomePresenter(home, _connection, _search, _texts, _logger, _lifetime).Initialize();

            _texts.SelectNext();

            Assert.That(header.PlayerView.Level, Is.EqualTo(In(NextLanguage, TextId.PlayerLevel, 7)));
            Assert.That(home.Caption, Is.EqualTo(In(NextLanguage, TextId.QuickMatchRules)));
        }

        [Test]
        public void Presenters_StopListeningWhenTheScopeEnds()
        {
            var header = new FakeHeaderView();
            var wallet = new FakeWalletView();
            var tabBar = new FakeTabBarView();
            var content = new FakeContentView();
            var home = new FakeHomeView();
            new HeaderPresenter(header, _profile, _windows, _texts, _logger, _lifetime).Initialize();
            new WalletPresenter(wallet, _profile, _wallet, _navigation, _lifetime).Initialize();
            new TabBarPresenter(tabBar, _navigation, _lifetime).Initialize();
            new ContentPresenter(content, _navigation, _lifetime).Initialize();
            new HomePresenter(home, _connection, _search, _texts, _logger, _lifetime).Initialize();

            _lifetime.Dispose();
            _profile.Value.Value = new PlayerProfile("Bob", 8, 0.5f, 1500);
            _wallet.Value.Value = 99;
            _connection.Value.Value = ConnectionStatus.Retrying;
            _navigation.Open(MainMenuTab.Tournaments);
            header.Chat.OnNext(Unit.Default);
            header.Settings.OnNext(Unit.Default);
            wallet.GoldView.Add.OnNext(Unit.Default);
            tabBar.Clicks.OnNext((int)MainMenuTab.Leaderboard);
            home.QuickMatch.OnNext(Unit.Default);
            home.ChangeRules.OnNext(Unit.Default);

            Assert.That(header.PlayerView.Name, Is.EqualTo("Alice"));
            Assert.That(wallet.PointsView.Amount, Is.EqualTo(1480));
            Assert.That(wallet.GoldView.Amount, Is.EqualTo(2350));
            Assert.That(tabBar.Selected, Is.EqualTo((int)MainMenuTab.Home));
            Assert.That(content.Shown, Is.EqualTo(new[] { "Home" }));
            Assert.That(home.QuickMatchAvailable, Is.True);
            Assert.That(_log.Messages, Is.Empty);
            Assert.That(_windows.Opened, Is.Empty);
            Assert.That(_scenes.Opened, Is.Empty);
            Assert.That(_navigation.CurrentTab.CurrentValue, Is.EqualTo(MainMenuTab.Tournaments));
        }
    }
}
