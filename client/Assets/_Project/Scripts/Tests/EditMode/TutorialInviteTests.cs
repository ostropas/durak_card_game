using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Search;
using Durak.Client.MainMenu.Tutorial;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TutorialInviteTests
    {
        private static readonly CatalogTable FreeTable = new(Id: 2, Entry: 0, Prize: 10, MinRating: null);
        private static readonly CatalogTable PaidTable = new(Id: 5, Entry: 200, Prize: 350, MinRating: null);

        private FakeRealtimeClient _client;
        private FakeConnectionStatus _connection;
        private FakeApiClient _api;
        private TableCatalog _catalog;
        private OpponentSearch _search;
        private TutorialModel _tutorial;
        private MainMenuNavigation _navigation;
        private FakeTutorialInviteView _view;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _api = new FakeApiClient();
            _lifetime = new ScopeLifetime();
            var time = new FakeTimeProvider();
            _catalog = new TableCatalog(_api, _connection, TestRetries.On(time), time, new Logger(new RecordingLogHandler()), _lifetime);
            _catalog.Initialize();
            _search = new OpponentSearch(_client, _connection, new FakeSceneNavigation(), time, _lifetime);
            _search.Initialize();
            _tutorial = new TutorialModel(_client, _lifetime);
            _tutorial.Initialize();
            _navigation = new MainMenuNavigation();
            _view = new FakeTutorialInviteView();
            var profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1000));
            var access = new TableAccess(_catalog, profile, new FakeWalletModel(1000), _connection, new FakeTexts());
            new TutorialInvitePresenter(_view, _tutorial, access, _search, _navigation, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _navigation.Dispose();
            _tutorial.Dispose();
            _search.Dispose();
            _catalog.Dispose();
        }

        [Test]
        public void Newcomer_IsInvitedOnceTheFreeTableIsThere()
        {
            WelcomeNewcomer();
            Assert.That(_view.IsShown, Is.False);

            Load(PaidTable, FreeTable);

            Assert.That(_view.IsShown, Is.True);
        }

        [Test]
        public void WithoutAFreeTable_NobodyIsInvited()
        {
            WelcomeNewcomer();

            Load(PaidTable);

            Assert.That(_view.IsShown, Is.False);
        }

        [Test]
        public void Invitation_WaitsWhileThereIsNoConnection()
        {
            Invite();

            _connection.Value.Value = ConnectionStatus.Retrying;
            Assert.That(_view.IsShown, Is.False);

            _connection.Value.Value = ConnectionStatus.Connected;
            Assert.That(_view.IsShown, Is.True);
        }

        [Test]
        public void Invitation_BelongsToTheHomeTab()
        {
            Invite();

            _navigation.Open(MainMenuTab.Shop);
            Assert.That(_view.IsShown, Is.False);

            _navigation.Open(MainMenuTab.Home);
            Assert.That(_view.IsShown, Is.True);
        }

        [Test]
        public void Search_ClosesTheInvitation()
        {
            Invite();

            _search.StartTutorial(FreeTable.Id);

            Assert.That(_view.IsShown, Is.False);
        }

        [Test]
        public void Skip_ClosesTheInvitation()
        {
            Invite();

            _view.Skip.OnNext(Unit.Default);

            Assert.That(_view.IsShown, Is.False);
            Assert.That(_tutorial.IsOffered.CurrentValue, Is.False);
        }

        private void Invite()
        {
            WelcomeNewcomer();
            Load(FreeTable);
            Assert.That(_view.IsShown, Is.True);
        }

        private void WelcomeNewcomer() =>
            _client.Receive(MessageType.Welcome, new Welcome(Guid.Empty, ActiveMatchId: null, IsNewcomer: true));

        private void Load(params CatalogTable[] tables)
        {
            _api.Answer(tables);
            _catalog.Reload();
        }
    }
}
