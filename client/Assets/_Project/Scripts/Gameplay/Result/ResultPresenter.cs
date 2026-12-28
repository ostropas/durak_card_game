using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Root.Navigation;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Result
{
    public sealed class ResultPresenter : IInitializable
    {
        private readonly IResultView _view;
        private readonly IMatchModel _model;
        private readonly MatchPlayback _playback;
        private readonly IMatchService _match;
        private readonly ISceneNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public ResultPresenter(
            IResultView view,
            IMatchModel model,
            MatchPlayback playback,
            IMatchService match,
            ISceneNavigation navigation,
            IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _playback = playback;
            _match = match;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _playback.Shown
                .Subscribe(_view, static (shown, view) => Show(shown?.State, view))
                .AddTo(_lifetime);

            _model.Reward
                .Subscribe(_view, static (ended, view) => view.ShowReward(ended == null ? "" : MatchText.Reward(ended)))
                .AddTo(_lifetime);

            _view.PlayAgainClicked
                .Subscribe(_match, static (_, match) => match.PlayAgain())
                .AddTo(_lifetime);

            _view.MainMenuClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenMainMenu())
                .AddTo(_lifetime);
        }

        private static void Show(MatchState state, IResultView view)
        {
            if (state is not { IsFinished: true })
            {
                view.Hide();
                return;
            }

            if (state.View.Loser is not { } loser)
            {
                view.Show("Draw", "Nobody is the durak");
            }
            else if (loser == state.View.Seat)
            {
                view.Show("You lose", "You are the durak");
            }
            else
            {
                view.Show("You win!", state.IsConceded ? $"{MatchText.Opponent(state)} left the match" : $"{MatchText.Opponent(state)} is the durak");
            }
        }
    }
}
