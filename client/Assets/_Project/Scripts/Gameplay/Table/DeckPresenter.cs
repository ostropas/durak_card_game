using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Table
{
    public sealed class DeckPresenter : IInitializable
    {
        private readonly DeckView _view;
        private readonly MatchPlayback _playback;
        private readonly IScopeLifetime _lifetime;

        public DeckPresenter(DeckView view, MatchPlayback playback, IScopeLifetime lifetime)
        {
            _view = view;
            _playback = playback;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _playback.Shown
                .Subscribe(_view, static (shown, view) => Show(shown?.State, view))
                .AddTo(_lifetime);

        private static void Show(MatchState state, DeckView view)
        {
            if (state == null)
            {
                view.Hide();
                return;
            }

            view.Show(state.View);
        }
    }
}
