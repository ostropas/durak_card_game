using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Tutorial
{
    public sealed class TutorialGuide : IInitializable, IDisposable
    {
        // The explanations of the goal and of the trump follow each other with their buttons almost in the same place.
        private static readonly TimeSpan DoubleTapGuard = TimeSpan.FromSeconds(0.4);

        private readonly ReactiveProperty<TutorialHint> _hint = new();
        private readonly HashSet<TutorialStep> _learned = new();
        private readonly TutorialModel _tutorial;
        private readonly MatchPlayback _playback;
        private readonly IMatchModel _model;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private (TutorialStep Step, int Version)? _hinted;
        private long _hintedAt;

        public TutorialGuide(TutorialModel tutorial, MatchPlayback playback, IMatchModel model, TimeProvider time, IScopeLifetime lifetime)
        {
            _tutorial = tutorial;
            _playback = playback;
            _model = model;
            _time = time;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<TutorialHint> HintOrNull => _hint;

        public void Initialize() =>
            _playback.ActionsOnceShown
                .CombineLatest(_model.CardsBeingPlayed, static (actions, played) => actions.Count > 0 && played.Count == 0)
                .Subscribe(this, static (isWaitingForPlayer, guide) => guide.Follow(isWaitingForPlayer))
                .AddTo(_lifetime);

        public void Dispose() => _hint.Dispose();

        public void Next()
        {
            if (_hint.Value is { StopsTheGame: true } explanation && _time.GetElapsedTime(_hintedAt) >= DoubleTapGuard)
            {
                _learned.Add(explanation.Step);
                Follow(isWaitingForPlayer: true);
            }
        }

        private void Follow(bool isWaitingForPlayer)
        {
            if (!isWaitingForPlayer || !_tutorial.IsRunning.CurrentValue)
            {
                _hint.Value = null;
                return;
            }

            var state = _playback.Shown.CurrentValue.State;
            if (_hinted is { } hinted && hinted.Version != state.Version)
            {
                _learned.Add(hinted.Step);
            }

            var hint = TutorialSteps.InOrderToExplain(state).FirstOrDefault(step => !_learned.Contains(step.Step));
            _hinted = hint == null ? null : (hint.Step, state.Version);
            _hintedAt = _time.GetTimestamp();
            _hint.Value = hint;
        }
    }
}
