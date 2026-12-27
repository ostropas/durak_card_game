using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Leave;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class LeavingAMatchTests
    {
        private FakeMatch _match;
        private FakeWindowService _windows;
        private FakeSceneNavigation _navigation;
        private RecordingLogHandler _log;
        private ScopeLifetime _lifetime;
        private FakeLeaveMatchView _view;
        private CompositeDisposable _untilClosed;
        private TableExit _exit;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _windows = new FakeWindowService();
            _navigation = new FakeSceneNavigation();
            _log = new RecordingLogHandler();
            _lifetime = new ScopeLifetime();
            _view = new FakeLeaveMatchView();
            _untilClosed = new CompositeDisposable();
            _exit = new TableExit(_match, _match, _windows, _navigation, new Logger(_log), _lifetime);
        }

        [TearDown]
        public void TearDown()
        {
            _untilClosed.Dispose();
            _lifetime.Dispose();
        }

        [Test]
        public void ExitDuringAMatch_AsksFirst()
        {
            _match.Value.Value = State();

            _exit.LeaveOrAskFirst();

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(LeaveMatchPresenter) }));
            Assert.That(_navigation.Opened, Is.Empty);
            Assert.That(_match.LeavesBeforeTheDeal, Is.Zero);
        }

        [Test]
        public void ExitWithoutAMatchInPlay_LeavesAtOnce([Values] bool finished)
        {
            _match.Value.Value = finished ? State(phase: MatchPhase.Finished, loser: 0) : null;

            _exit.LeaveOrAskFirst();

            Assert.That(_match.LeavesBeforeTheDeal, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
            Assert.That(_windows.Opened, Is.Empty);
        }

        [Test]
        public void QuestionThatFailsToOpen_IsLogged()
        {
            _match.Value.Value = State();
            _windows.Failure = new InvalidOperationException("no such window");

            _exit.LeaveOrAskFirst();

            Assert.That(_log.Messages, Has.Some.Contains("no such window"));
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void Leave_ConcedesTheMatchAndOpensTheMainMenu()
        {
            Ask();

            _view.Leave.OnNext(Unit.Default);

            Assert.That(_match.Concessions, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
        }

        [Test]
        public void Stay_ClosesTheQuestionAndKeepsTheMatch()
        {
            Ask();

            _view.Stay.OnNext(Unit.Default);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(LeaveMatchPresenter) }));
            Assert.That(_match.Concessions, Is.Zero);
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void MatchThatEnds_ClosesTheQuestion()
        {
            Ask();

            _match.Value.Value = State(version: 8);
            Assert.That(_windows.Closed, Is.Empty);
            _match.Value.Value = State(phase: MatchPhase.Finished, loser: 0);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(LeaveMatchPresenter) }));
        }

        private void Ask()
        {
            _match.Value.Value = State();
            new LeaveMatchPresenter(_view, _match, _match, _navigation, _windows).Open(_untilClosed);
        }
    }
}
