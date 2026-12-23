using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.TurnTimer;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TurnTimerTests
    {
        private const int Opponent = 0;
        private const int Player = 1;

        private FakeMatch _match;
        private FakeTurnTimerView _view;
        private FakeTimeProvider _time;
        private FakeFrameProvider _frames;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _view = new FakeTurnTimerView();
            _time = new FakeTimeProvider();
            _frames = new FakeFrameProvider();
            _lifetime = new ScopeLifetime();
            new TurnTimerPresenter(_view, _match, _time, _frames, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [Test]
        public void Time_RunsDownFromTheMomentTheMessageArrives()
        {
            Wait(5);
            _match.Value.Value = State(clock: new SeatClock(Player, 15_000, 20_000));
            Assert.That(_view.Left, Is.EqualTo(0.75f));

            Wait(5);
            Assert.That(_view.Left, Is.EqualTo(0.5f));

            Wait(60);
            Assert.That(_view.Left, Is.Zero);
        }

        [Test]
        public void Timer_FollowsThePlayerTheMatchWaitsFor()
        {
            Assert.That(_view.IsPlayersTurn, Is.Null);

            _match.Value.Value = State(clock: new SeatClock(Player, 20_000, 20_000));
            Assert.That(_view.IsPlayersTurn, Is.True);
            Wait(10);

            _match.Value.Value = State(clock: new SeatClock(Opponent, 20_000, 20_000));
            Assert.That(_view.IsPlayersTurn, Is.False);
            Assert.That(_view.Left, Is.EqualTo(1f));

            _match.Value.Value = State(clock: null);
            Assert.That(_view.IsPlayersTurn, Is.Null);
            Wait(1);
            Assert.That(_view.Left, Is.EqualTo(1f));
        }

        private void Wait(double seconds)
        {
            _time.Advance(TimeSpan.FromSeconds(seconds));
            _frames.Advance();
        }
    }
}
