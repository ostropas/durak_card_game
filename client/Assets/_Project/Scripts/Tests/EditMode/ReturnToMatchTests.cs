using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Return;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ReturnToMatchTests
    {
        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");
        private static readonly Guid Match = new("0a1b2c3d-0000-0000-0000-000000000002");

        private FakeRealtimeClient _client;
        private FakeConnectionStatus _connection;
        private FakeWindowService _windows;
        private FakeSceneNavigation _navigation;
        private RecordingLogHandler _log;
        private ScopeLifetime _lifetime;
        private ScopeLifetime _mainMenu;
        private InterruptedMatch _interrupted;
        private FakeReturnToMatchView _view;
        private ReturnToMatchPresenter _presenter;
        private CompositeDisposable _untilClosed;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _windows = new FakeWindowService();
            _navigation = new FakeSceneNavigation();
            _log = new RecordingLogHandler();
            _lifetime = new ScopeLifetime();
            _interrupted = new InterruptedMatch(_client, _lifetime);
            _interrupted.Initialize();
            _view = new FakeReturnToMatchView();
            _presenter = new ReturnToMatchPresenter(_view, _interrupted, _client, _connection, _navigation, _windows);
            _untilClosed = new CompositeDisposable();
            OpenTheMainMenu();
        }

        [TearDown]
        public void TearDown()
        {
            _untilClosed.Dispose();
            _mainMenu.Dispose();
            _lifetime.Dispose();
            _interrupted.Dispose();
        }

        [Test]
        public void MatchLeftRunning_IsOfferedInTheMainMenu()
        {
            Assert.That(_windows.Opened, Is.Empty);

            Welcome(Match);

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(ReturnToMatchPresenter) }));
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void LaunchWithoutAMatch_OffersNothing()
        {
            Welcome(null);

            Assert.That(_windows.Opened, Is.Empty);
        }

        [Test]
        public void OfferThatFailsToOpen_IsLogged()
        {
            _windows.Failure = new InvalidOperationException("no such window");

            Welcome(Match);

            Assert.That(_log.Messages, Has.Some.Contains("no such window"));
        }

        [Test]
        public void Return_OpensTheTable()
        {
            Offer();

            _view.Return.OnNext(Unit.Default);

            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "Gameplay" }));
            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void Leave_ConcedesTheMatch_AndTheOfferStaysUntilTheServerEndsIt()
        {
            Offer();

            _view.Leave.OnNext(Unit.Default);

            Assert.That(_client.Sent, Is.EqualTo(new[] { (MessageType.Concede, (object)new Concede(Match)) }));
            Assert.That(_windows.Closed, Is.Empty);
            Assert.That(_navigation.Opened, Is.Empty);

            Update(MatchPhase.Finished);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(ReturnToMatchPresenter) }));
        }

        [Test]
        public void MatchThatEndsWithoutThePlayer_ClosesTheOffer()
        {
            Offer();

            Update(MatchPhase.Attack);
            Assert.That(_windows.Closed, Is.Empty);
            Update(MatchPhase.Finished);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(ReturnToMatchPresenter) }));
        }

        [Test]
        public void MatchGoneAtTheNextConnect_ClosesTheOffer()
        {
            Offer();

            Welcome(Match);
            Assert.That(_windows.Closed, Is.Empty);
            Welcome(null);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(ReturnToMatchPresenter) }));
        }

        [Test]
        public void Leave_IsOfferedOnlyWhileTheServerCanHearIt()
        {
            _connection.Value.Value = ConnectionStatus.Retrying;
            Offer();
            Assert.That(_view.LeaveEnabled, Is.False);

            _connection.Value.Value = ConnectionStatus.Connected;

            Assert.That(_view.LeaveEnabled, Is.True);
        }

        [Test]
        public void ClosedOffer_KeepsTheMatch_UntilTheMainMenuCloses()
        {
            Offer();

            _untilClosed.Dispose();
            Assert.That(_interrupted.Id.CurrentValue, Is.EqualTo(Match));
            _mainMenu.Dispose();
            OpenTheMainMenu();

            Assert.That(_interrupted.Id.CurrentValue, Is.Null);
            Assert.That(_windows.Opened, Has.Count.EqualTo(1));
        }

        [Test]
        public void OfferOfAMatchThatIsGone_ClosesAtOnce()
        {
            _presenter.Open(_untilClosed);

            _view.Leave.OnNext(Unit.Default);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(ReturnToMatchPresenter) }));
            Assert.That(_client.Sent, Is.Empty);
        }

        private void OpenTheMainMenu()
        {
            _mainMenu = new ScopeLifetime();
            new ReturnToMatchOpener(_interrupted, _windows, new Logger(_log), _mainMenu).Initialize();
        }

        private void Offer()
        {
            Welcome(Match);
            _presenter.Open(_untilClosed);
        }

        private void Welcome(Guid? activeMatch) => _client.Receive(MessageType.Welcome, new Welcome(Player, activeMatch));

        private void Update(MatchPhase phase) =>
            _client.Receive(
                MessageType.MatchUpdate,
                new MatchUpdate(4, Array.Empty<MatchEvent>(), View(phase: phase), Array.Empty<MatchAction>()));
    }
}
