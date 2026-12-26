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
        private readonly IScopeLifetime _lifetime;

        public OpponentPresenter(OpponentView view, IMatchModel model, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _model.State
                .CombineLatest(_model.OpponentStatus, static (state, status) => (state, status))
                .Subscribe(_view, static (opponent, view) => Show(opponent.state, opponent.status, view))
                .AddTo(_lifetime);

        private static void Show(MatchState state, SeatStatus status, OpponentView view)
        {
            if (state == null)
            {
                view.Hide();
                return;
            }

            var takes = state.View.Phase == MatchPhase.Taking && !state.IsDefending;
            view.Show(MatchText.OpponentName(state, status), state.View.CardCounts[state.OpponentSeat], takes);
        }
    }
}
