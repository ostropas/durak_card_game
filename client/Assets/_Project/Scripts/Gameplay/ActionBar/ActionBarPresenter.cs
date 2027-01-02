using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.ActionBar
{
    public sealed class ActionBarPresenter : IInitializable
    {
        // Between the two taps of a double tap "Take" can replace "Done" in the same place, and a take-back can be followed by an offer for the card before.
        private static readonly TimeSpan DoubleTapGuard = TimeSpan.FromSeconds(0.4);

        private readonly IActionBarView _view;
        private readonly MatchPlayback _playback;
        private readonly IMatchModel _model;
        private readonly IMatchService _match;
        private readonly CardPlay _play;
        private readonly IProfileModel _profile;
        private readonly TutorialModel _tutorial;
        private readonly TutorialGuide _guide;
        private readonly MatchText _matchText;
        private readonly ITexts _texts;
        private readonly ISceneNavigation _navigation;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private string _shown;
        private long _shownAt;
        private long _takeBackOfferedAt;

        public ActionBarPresenter(
            IActionBarView view,
            MatchPlayback playback,
            IMatchModel model,
            IMatchService match,
            CardPlay play,
            IProfileModel profile,
            TutorialModel tutorial,
            TutorialGuide guide,
            MatchText matchText,
            ITexts texts,
            ISceneNavigation navigation,
            TimeProvider time,
            IScopeLifetime lifetime)
        {
            _view = view;
            _playback = playback;
            _model = model;
            _match = match;
            _play = play;
            _profile = profile;
            _tutorial = tutorial;
            _guide = guide;
            _matchText = matchText;
            _texts = texts;
            _navigation = navigation;
            _time = time;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _profile.Profile
                .Subscribe(_view, static (profile, view) => view.SetAvatar(profile.Avatar))
                .AddTo(_lifetime);

            _playback.Shown
                .CombineLatest(
                    _playback.ActionsOnceShown,
                    _play.Selected,
                    _model.IsMatchFound,
                    _model.NextMatchSearch,
                    _guide.HintOrNull,
                    _texts.Language,
                    static (shown, actions, selected, found, search, hint, _) => (shown?.State, actions, selected, found, search.Stage, hint))
                .Subscribe(this, static (match, presenter) =>
                    presenter.Show(match.State, match.actions, match.selected, match.found, match.Stage, match.hint))
                .AddTo(_lifetime);

            _view.ActionClicked
                .Subscribe(this, static (_, presenter) => presenter.Act())
                .AddTo(_lifetime);

            _playback.ActionsOnceShown
                .CombineLatest(_texts.Language, static (actions, _) => TakeBack(actions))
                .Subscribe(this, static (offer, presenter) => presenter.OfferTakeBack(offer))
                .AddTo(_lifetime);

            _view.TakeBackClicked
                .Subscribe(this, static (_, presenter) => presenter.PlayTakeBack())
                .AddTo(_lifetime);

            _model.TakeBackRefused
                .Subscribe(this, static (_, presenter) => presenter._view.ShowStatus(presenter._matchText.NotEnoughCoins))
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

        private void PlayTakeBack()
        {
            if (_time.GetElapsedTime(_takeBackOfferedAt) < DoubleTapGuard)
            {
                return;
            }

            if (TakeBack(_playback.ActionsOnceShown.CurrentValue) is { } offer)
            {
                _match.Play(offer);
            }
        }

        private void OfferTakeBack(MatchAction offerOrNull)
        {
            if (offerOrNull == null)
            {
                _view.HideTakeBack();
                return;
            }

            _takeBackOfferedAt = _time.GetTimestamp();
            _view.ShowTakeBack(_matchText.TakeBack(offerOrNull));
        }

        private void Show(
            MatchState state,
            IReadOnlyList<MatchAction> actions,
            Card selected,
            bool isMatchFound,
            NextMatchStage search,
            TutorialHint hint)
        {
            var isSearchOnItsOwnPanel = search != NextMatchStage.NotSearching;
            var isSaidElsewhere = isSearchOnItsOwnPanel || hint != null;
            _view.ShowStatus(isSaidElsewhere ? "" : _matchText.Status(state, actions, selected, isMatchFound));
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

        private string ButtonLabel(MatchState state, IReadOnlyList<MatchAction> actions)
        {
            if (state == null)
            {
                return _tutorial.IsRunning.CurrentValue ? null : _texts.Get(TextId.Cancel);
            }

            return EndOfBout(actions)?.Kind switch
            {
                null => null,
                MatchActionKind.Take => _texts.Get(TextId.Take),
                _ => _texts.Get(TextId.Done)
            };
        }

        // The server never offers both: only the defender takes, and only an attacker is done.
        private static MatchAction EndOfBout(IReadOnlyList<MatchAction> actions) =>
            actions.FirstOrDefault(static action => action.Kind is MatchActionKind.Take or MatchActionKind.Done);

        private static MatchAction TakeBack(IReadOnlyList<MatchAction> actions) =>
            actions.FirstOrDefault(static action => action.Kind == MatchActionKind.TakeBack);
    }
}
