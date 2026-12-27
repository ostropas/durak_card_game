using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Settings;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchPlayback : IInitializable, IDisposable
    {
        private static readonly TimeSpan LongestBacklog = TimeSpan.FromSeconds(3);

        private readonly Queue<MatchFrame> _queue = new();
        private readonly ReactiveProperty<MatchFrame> _shown = new();
        private readonly ReactiveProperty<IReadOnlyList<MatchAction>> _actionsOnceShown = new(Array.Empty<MatchAction>());
        private readonly SerialDisposable _wait = new();
        private readonly IMatchModel _model;
        private readonly ISettingsModel _settings;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private MatchState _latest;
        private long _shownAt;

        public MatchPlayback(IMatchModel model, ISettingsModel settings, TimeProvider time, IScopeLifetime lifetime)
        {
            _model = model;
            _settings = settings;
            _time = time;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<MatchFrame> Shown => _shown;
        public ReadOnlyReactiveProperty<IReadOnlyList<MatchAction>> ActionsOnceShown => _actionsOnceShown;

        public void Initialize() =>
            _model.State
                .Subscribe(this, static (state, playback) => playback.Receive(state))
                .AddTo(_lifetime);

        public void Dispose()
        {
            _wait.Dispose();
            _shown.Dispose();
            _actionsOnceShown.Dispose();
        }

        private void Receive(MatchState state)
        {
            var previous = _latest;
            _latest = state;
            if (state == null)
            {
                ShowAtOnce(null);
                return;
            }

            if (previous == null && state.Version == 0)
            {
                ShowDeal(state);
                return;
            }

            if (previous == null || state.EventsSincePrevious.Count == 0)
            {
                ShowAtOnce(new MatchFrame(state, MatchMotion.Appear, TimeSpan.Zero));
                return;
            }

            foreach (var frame in MatchFrames.Between(previous, state))
            {
                _queue.Enqueue(frame);
            }

            if (_queue.Aggregate(TimeSpan.Zero, static (sum, frame) => sum + frame.PreviousStaysFor) > LongestBacklog)
            {
                ShowAtOnce(new MatchFrame(state, MatchMotion.Appear, TimeSpan.Zero));
                return;
            }

            ShowDueFrames();
            if (_queue.Count > 0)
            {
                _actionsOnceShown.Value = Array.Empty<MatchAction>();
            }
        }

        // The same cards are shown twice: dealt with nothing to play, then with the actions once the last card has landed.
        private void ShowDeal(MatchState state)
        {
            var dealtFor = _settings.PerformanceMode.CurrentValue ? TimeSpan.Zero : MatchFrames.Deal(state.View);
            ShowAtOnce(new MatchFrame(state.UnplayableStep(state.View), MatchMotion.Deal, TimeSpan.Zero));
            _queue.Enqueue(new MatchFrame(state, MatchMotion.Move, dealtFor));
            ShowDueFrames();
        }

        private void ShowAtOnce(MatchFrame frame)
        {
            _queue.Clear();
            _wait.Disposable = null;
            Show(frame);
        }

        private void ShowDueFrames()
        {
            while (_queue.Count > 0)
            {
                var left = _queue.Peek().PreviousStaysFor - _time.GetElapsedTime(_shownAt);
                if (left > TimeSpan.Zero)
                {
                    _wait.Disposable = Observable.Timer(left, _time).Subscribe(this, static (_, playback) => playback.ShowDueFrames());
                    return;
                }

                Show(_queue.Dequeue());
            }
        }

        private void Show(MatchFrame frame)
        {
            _shownAt = _time.GetTimestamp();
            _shown.Value = frame;
            if (_queue.Count == 0)
            {
                _actionsOnceShown.Value = frame?.State.AvailableActions ?? Array.Empty<MatchAction>();
            }
        }
    }
}
