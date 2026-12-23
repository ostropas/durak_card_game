using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Table
{
    public sealed class DeckPresenter : IInitializable
    {
        private readonly DeckView _view;
        private readonly IMatchModel _model;
        private readonly IScopeLifetime _lifetime;

        public DeckPresenter(DeckView view, IMatchModel model, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _model.State
                .Subscribe(_view, static (state, view) => Show(state, view))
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
