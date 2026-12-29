using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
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
        private readonly MatchText _matchText;
        private readonly ITexts _texts;
        private readonly ISceneNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public ResultPresenter(
            IResultView view,
            IMatchModel model,
            MatchPlayback playback,
            IMatchService match,
            MatchText matchText,
            ITexts texts,
            ISceneNavigation navigation,
            IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _playback = playback;
            _match = match;
            _matchText = matchText;
            _texts = texts;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _playback.Shown
                .CombineLatest(_texts.Language, static (shown, _) => shown?.State)
                .Subscribe(this, static (state, presenter) => presenter.Show(state))
                .AddTo(_lifetime);

            _model.Reward
                .CombineLatest(_texts.Language, static (ended, _) => ended)
                .Subscribe(this, static (ended, presenter) => presenter.ShowReward(ended))
                .AddTo(_lifetime);

            _view.PlayAgainClicked
                .Subscribe(_match, static (_, match) => match.PlayAgain())
                .AddTo(_lifetime);

            _view.MainMenuClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenMainMenu())
                .AddTo(_lifetime);
        }

        private void Show(MatchState state)
        {
            if (state is not { IsFinished: true })
            {
                _view.Hide();
                return;
            }

            var (title, details) = _matchText.Result(state);
            _view.Show(title, details);
        }

        private void ShowReward(MatchEnded ended) => _view.ShowReward(ended == null ? "" : _matchText.Reward(ended));
    }
}
