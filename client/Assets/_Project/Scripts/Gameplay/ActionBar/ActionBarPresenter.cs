using System;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.ActionBar
{
    public sealed class ActionBarPresenter : IInitializable
    {
        // The bot answers at once, so "Take" can replace "Done" between the two taps of a double tap.
        private static readonly TimeSpan DoubleTapGuard = TimeSpan.FromSeconds(0.4);

        private readonly IActionBarView _view;
        private readonly IMatchModel _model;
        private readonly IMatchService _match;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private MatchActionKind? _shown;
        private long _shownAt;

        public ActionBarPresenter(IActionBarView view, IMatchModel model, IMatchService match, TimeProvider time, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _match = match;
            _time = time;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _model.State
                .Subscribe(this, static (state, presenter) => presenter.Show(state))
                .AddTo(_lifetime);

            _view.ActionClicked
                .Subscribe(this, static (_, presenter) => presenter.PlayAction())
                .AddTo(_lifetime);
        }

        private void PlayAction()
        {
            var action = EndOfBout(_model.State.CurrentValue);
            if (action != null && _time.GetElapsedTime(_shownAt) >= DoubleTapGuard)
            {
                _match.Play(action);
            }
        }

        private void Show(MatchState state)
        {
            _view.ShowStatus(MatchText.Status(state));
            var action = EndOfBout(state);
            if (action?.Kind != _shown)
            {
                _shown = action?.Kind;
                _shownAt = _time.GetTimestamp();
            }

            if (action == null)
            {
                _view.HideAction();
                return;
            }

            _view.ShowAction(action.Kind == MatchActionKind.Take ? "Take" : "Done");
        }

        // The server never offers both: only the defender takes, and only an attacker is done.
        private static MatchAction EndOfBout(MatchState state) =>
            state?.AvailableActions.FirstOrDefault(static action => action.Kind is MatchActionKind.Take or MatchActionKind.Done);
    }
}
