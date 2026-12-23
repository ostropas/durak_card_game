using System;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.ActionBar
{
    public sealed class ActionBarPresenter : IInitializable
    {
        // The buttons share one place, and "Take" can replace "Done" between the two taps of a double tap.
        private static readonly TimeSpan DoubleTapGuard = TimeSpan.FromSeconds(0.4);

        private readonly IActionBarView _view;
        private readonly IMatchModel _model;
        private readonly IMatchService _match;
        private readonly ISceneNavigation _navigation;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private string _shown;
        private long _shownAt;

        public ActionBarPresenter(
            IActionBarView view,
            IMatchModel model,
            IMatchService match,
            ISceneNavigation navigation,
            TimeProvider time,
            IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _match = match;
            _navigation = navigation;
            _time = time;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _model.State
                .Subscribe(this, static (state, presenter) => presenter.Show(state))
                .AddTo(_lifetime);

            _view.ActionClicked
                .Subscribe(this, static (_, presenter) => presenter.Act())
                .AddTo(_lifetime);
        }

        private void Act()
        {
            if (_time.GetElapsedTime(_shownAt) < DoubleTapGuard)
            {
                return;
            }

            var state = _model.State.CurrentValue;
            if (state == null)
            {
                _navigation.OpenMainMenu();
                return;
            }

            if (EndOfBout(state) is { } action)
            {
                _match.Play(action);
            }
        }

        private void Show(MatchState state)
        {
            _view.ShowStatus(MatchText.Status(state));
            var label = ButtonLabel(state);
            if (label != _shown)
            {
                _shown = label;
                _shownAt = _time.GetTimestamp();
            }

            if (label == null)
            {
                _view.HideAction();
                return;
            }

            _view.ShowAction(label);
        }

        private static string ButtonLabel(MatchState state)
        {
            if (state == null)
            {
                return "Cancel";
            }

            return EndOfBout(state)?.Kind switch
            {
                null => null,
                MatchActionKind.Take => "Take",
                _ => "Done"
            };
        }

        // The server never offers both: only the defender takes, and only an attacker is done.
        private static MatchAction EndOfBout(MatchState state) =>
            state.AvailableActions.FirstOrDefault(static action => action.Kind is MatchActionKind.Take or MatchActionKind.Done);
    }
}
