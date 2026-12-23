using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.TurnTimer
{
    public sealed class TurnTimerPresenter : IInitializable
    {
        private readonly ITurnTimerView _view;
        private readonly IMatchModel _model;
        private readonly TimeProvider _time;
        private readonly FrameProvider _frames;
        private readonly IScopeLifetime _lifetime;
        private SeatClock _clock;
        private long _receivedAt;

        public TurnTimerPresenter(ITurnTimerView view, IMatchModel model, TimeProvider time, FrameProvider frames, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _time = time;
            _frames = frames;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _model.State
                .Subscribe(this, static (state, presenter) => presenter.Start(state))
                .AddTo(_lifetime);

            Observable.EveryUpdate(_frames)
                .Where(this, static (_, presenter) => presenter._clock != null)
                .Subscribe(this, static (_, presenter) => presenter.ShowTimeLeft())
                .AddTo(_lifetime);
        }

        private void Start(MatchState state)
        {
            _clock = state?.Clock;
            if (_clock == null)
            {
                _view.Hide();
                return;
            }

            _receivedAt = _time.GetTimestamp();
            _view.Show(_clock.Seat == state.View.Seat);
            ShowTimeLeft();
        }

        private void ShowTimeLeft()
        {
            var left = _clock.RemainingMilliseconds - _time.GetElapsedTime(_receivedAt).TotalMilliseconds;
            _view.SetLeft((float)Math.Max(left / _clock.TurnMilliseconds, 0));
        }
    }
}
