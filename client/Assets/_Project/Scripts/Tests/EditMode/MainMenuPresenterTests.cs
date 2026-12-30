using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Profile;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.Root.Player;
using Durak.Client.UI.Settings;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MainMenuPresenterTests
    {
        private ScopeLifetime _lifetime;
        private MainMenuNavigation _navigation;
        private FakeProfileModel _profile;
        private FakeWalletModel _wallet;
        private FakeWindowService _windows;
        private RecordingLogHandler _log;
        private Logger _logger;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _navigation = new MainMenuNavigation();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1480));
            _wallet = new FakeWalletModel(2350);
            _windows = new FakeWindowService();
            _log = new RecordingLogHandler();
            _logger = new Logger(_log);
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _navigation.Dispose();
        }

        [Test]
        public void Header_ShowsTheProfileOnInitialize()
        {
            var view = new FakeHeaderView();

            new HeaderPresenter(view, _profile, _windows, _logger, _lifetime).Initialize();

            Assert.That(view.PlayerView.Name, Is.EqualTo("Alice"));
            Assert.That(view.PlayerView.Avatar, Is.EqualTo(AvatarId.Dancer));
            Assert.That(view.PlayerView.Rating, Is.EqualTo(1480));
        }

        [Test]
        public void Header_FollowsProfileChanges()
        {
            var view = new FakeHeaderView();
            new HeaderPresenter(view, _profile, _windows, _logger, _lifetime).Initialize();

            _profile.Value.Value = new PlayerProfile("Bob", AvatarId.Captain, 1500);

            Assert.That(view.PlayerView.Name, Is.EqualTo("Bob"));
            Assert.That(view.PlayerView.Avatar, Is.EqualTo(AvatarId.Captain));
            Assert.That(view.PlayerView.Rating, Is.EqualTo(1500));
        }

        [Test]
        public void Header_SettingsTapOpensTheSettingsWindow()
        {
            var view = new FakeHeaderView();
            new HeaderPresenter(view, _profile, _windows, _logger, _lifetime).Initialize();

            view.Settings.OnNext(Unit.Default);

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(SettingsPresenter) }));
        }

        [Test]
        public void Header_TapOnThePlayerOpensTheProfileWindow()
        {
            var view = new FakeHeaderView();
            new HeaderPresenter(view, _profile, _windows, _logger, _lifetime).Initialize();

            view.PlayerView.Clicks.OnNext(Unit.Default);

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(ProfilePresenter) }));
        }

        [Test]
        public void Header_FailedSettingsOpen_IsLogged()
        {
            var view = new FakeHeaderView();
            _windows.Failure = new InvalidOperationException("Window_Settings is missing");
            new HeaderPresenter(view, _profile, _windows, _logger, _lifetime).Initialize();

            view.Settings.OnNext(Unit.Default);

            Assert.That(_log.Messages, Is.EqualTo(new[] { "Window_Settings is missing" }));
        }

        [Test]
        public void Wallet_ShowsCoinsAsGoldOnInitialize()
        {
            var view = new FakeWalletView();

            new WalletPresenter(view, _wallet, _navigation, _lifetime).Initialize();

            Assert.That(view.GoldView.Amount, Is.EqualTo(2350));
        }

        [Test]
        public void Wallet_FollowsCoinChanges()
        {
            var view = new FakeWalletView();
            new WalletPresenter(view, _wallet, _navigation, _lifetime).Initialize();

            _wallet.Value.Value = 2400;

            Assert.That(view.GoldView.Amount, Is.EqualTo(2400));
        }

        [Test]
        public void Wallet_ShowsTheCrystalsAndFollowsThem()
        {
            var view = new FakeWalletView();
            _wallet.CrystalsValue.Value = 340;
            new WalletPresenter(view, _wallet, _navigation, _lifetime).Initialize();
            Assert.That(view.CrystalsView.Amount, Is.EqualTo(340));

            _wallet.CrystalsValue.Value = 890;

            Assert.That(view.CrystalsView.Amount, Is.EqualTo(890));
        }

        [Test]
        public void Wallet_ThePlusOfTheCrystals_OpensTheShopAtTheCrystals()
        {
            var view = new FakeWalletView();
            var opened = 0;
            using var crystals = _navigation.CrystalsOpened.Subscribe(_ => opened++);
            new WalletPresenter(view, _wallet, _navigation, _lifetime).Initialize();

            view.CrystalsView.Add.OnNext(Unit.Default);

            Assert.That(_navigation.CurrentTab.CurrentValue, Is.EqualTo(MainMenuTab.Shop));
            Assert.That(opened, Is.EqualTo(1));
        }

        [Test]
        public void TabBar_SelectsTheCurrentTabAndOpensTheTappedOne()
        {
            var view = new FakeTabBarView();
            _navigation.Open(MainMenuTab.Events);
            new TabBarPresenter(view, _navigation, _lifetime).Initialize();
            Assert.That(view.Selected, Is.EqualTo((int)MainMenuTab.Events));

            view.Clicks.OnNext((int)MainMenuTab.Shop);

            Assert.That(_navigation.CurrentTab.CurrentValue, Is.EqualTo(MainMenuTab.Shop));
            Assert.That(view.Selected, Is.EqualTo((int)MainMenuTab.Shop));
        }

        [Test]
        public void Content_FollowsTheTab()
        {
            var view = new FakeContentView();
            new ContentPresenter(view, _navigation, _lifetime).Initialize();

            _navigation.Open(MainMenuTab.Shop);
            _navigation.Open(MainMenuTab.Home);
            _navigation.Open(MainMenuTab.Events);

            Assert.That(view.Shown, Is.EqualTo(new[] { "Home", "Shop", "Home", "Events" }));
        }

        [Test]
        public void Presenters_StopListeningWhenTheScopeEnds()
        {
            var header = new FakeHeaderView();
            var wallet = new FakeWalletView();
            var tabBar = new FakeTabBarView();
            var content = new FakeContentView();
            new HeaderPresenter(header, _profile, _windows, _logger, _lifetime).Initialize();
            new WalletPresenter(wallet, _wallet, _navigation, _lifetime).Initialize();
            new TabBarPresenter(tabBar, _navigation, _lifetime).Initialize();
            new ContentPresenter(content, _navigation, _lifetime).Initialize();

            _lifetime.Dispose();
            _profile.Value.Value = new PlayerProfile("Bob", AvatarId.Captain, 1500);
            _wallet.Value.Value = 99;
            _navigation.Open(MainMenuTab.Events);
            header.Settings.OnNext(Unit.Default);
            wallet.CrystalsView.Add.OnNext(Unit.Default);
            tabBar.Clicks.OnNext((int)MainMenuTab.Shop);

            Assert.That(header.PlayerView.Name, Is.EqualTo("Alice"));
            Assert.That(wallet.GoldView.Amount, Is.EqualTo(2350));
            Assert.That(tabBar.Selected, Is.EqualTo((int)MainMenuTab.Home));
            Assert.That(content.Shown, Is.EqualTo(new[] { "Home" }));
            Assert.That(_windows.Opened, Is.Empty);
            Assert.That(_navigation.CurrentTab.CurrentValue, Is.EqualTo(MainMenuTab.Events));
        }
    }
}
