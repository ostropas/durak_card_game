using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Localization;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Opponent
{
    public sealed class OpponentPresenter : IInitializable
    {
        private readonly OpponentView _view;
        private readonly IMatchModel _model;
        private readonly MatchPlayback _playback;
        private readonly MatchText _matchText;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        public OpponentPresenter(
            OpponentView view,
            IMatchModel model,
            MatchPlayback playback,
            MatchText matchText,
            ITexts texts,
            IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _playback = playback;
            _matchText = matchText;
            _texts = texts;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _playback.Shown
                .CombineLatest(_model.OpponentStatus, _texts.Language, static (shown, status, _) => (shown, status))
                .Subscribe(this, static (opponent, presenter) => presenter.Show(opponent.shown, opponent.status))
                .AddTo(_lifetime);

        private void Show(MatchFrame shown, SeatStatus status)
        {
            if (shown == null)
            {
                _view.Hide();
                return;
            }

            var state = shown.State;
            var takes = state.View.Phase == MatchPhase.Taking && !state.IsDefending;
            var (name, avatarOrNullForBot) = _matchText.Opponent(state, status);
            _view.Show(name, avatarOrNullForBot, state.View.CardCounts[state.OpponentSeat], takes, isDeal: shown.Motion == MatchMotion.Deal);
        }
    }
}
