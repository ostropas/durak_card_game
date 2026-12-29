using System;
using System.Collections.Generic;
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
        private readonly MatchPlayback _playback;
        private readonly IMatchModel _model;
        private readonly IMatchService _match;
        private readonly CardPlay _play;
        private readonly ISceneNavigation _navigation;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private string _shown;
        private long _shownAt;

        public ActionBarPresenter(
            IActionBarView view,
            MatchPlayback playback,
            IMatchModel model,
            IMatchService match,
            CardPlay play,
            ISceneNavigation navigation,
            TimeProvider time,
            IScopeLifetime lifetime)
        {
            _view = view;
            _playback = playback;
            _model = model;
            _match = match;
            _play = play;
            _navigation = navigation;
            _time = time;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _playback.Shown
                .CombineLatest(
                    _playback.ActionsOnceShown,
                    _play.Selected,
                    _model.IsMatchFound,
                    _model.NextMatchSearch,
                    static (shown, actions, selected, found, search) => (shown?.State, actions, selected, found, search))
                .Subscribe(this, static (match, presenter) => presenter.Show(match.State, match.actions, match.selected, match.found, match.search))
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

            if (_playback.Shown.CurrentValue == null)
            {
                _match.LeaveBeforeTheDeal();
                _navigation.OpenMainMenu();
                return;
            }

            if (EndOfBout(_playback.ActionsOnceShown.CurrentValue) is { } action)
            {
                _match.Play(action);
            }
        }

        private void Show(MatchState state, IReadOnlyList<MatchAction> actions, Card selected, bool isMatchFound, NextMatchStage search)
        {
            var isSearchOnItsOwnPanel = search != NextMatchStage.NotSearching;
            _view.ShowStatus(isSearchOnItsOwnPanel ? "" : MatchText.Status(state, actions, selected, isMatchFound));
            var label = isSearchOnItsOwnPanel ? null : ButtonLabel(state, actions);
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

        private static string ButtonLabel(MatchState state, IReadOnlyList<MatchAction> actions)
        {
            if (state == null)
            {
                return "Cancel";
            }

            return EndOfBout(actions)?.Kind switch
            {
                null => null,
                MatchActionKind.Take => "Take",
                _ => "Done"
            };
        }

        // The server never offers both: only the defender takes, and only an attacker is done.
        private static MatchAction EndOfBout(IReadOnlyList<MatchAction> actions) =>
            actions.FirstOrDefault(static action => action.Kind is MatchActionKind.Take or MatchActionKind.Done);
    }
}
