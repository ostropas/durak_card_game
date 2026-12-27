using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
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
        private readonly IScopeLifetime _lifetime;

        public OpponentPresenter(OpponentView view, IMatchModel model, MatchPlayback playback, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _playback = playback;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _playback.Shown
                .CombineLatest(_model.OpponentStatus, static (shown, status) => (shown, status))
                .Subscribe(_view, static (opponent, view) => Show(opponent.shown, opponent.status, view))
                .AddTo(_lifetime);

        private static void Show(MatchFrame shown, SeatStatus status, OpponentView view)
        {
            if (shown == null)
            {
                view.Hide();
                return;
            }

            var state = shown.State;
            var takes = state.View.Phase == MatchPhase.Taking && !state.IsDefending;
            view.Show(MatchText.OpponentName(state, status), state.View.CardCounts[state.OpponentSeat], takes, isDeal: shown.Motion == MatchMotion.Deal);
        }
    }
}
