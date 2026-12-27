using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Match;
using Durak.Client.UI.Search;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Search
{
    public sealed class NextMatchSearchPresenter : IInitializable
    {
        private readonly ISearchView _view;
        private readonly IMatchModel _model;
        private readonly TableExit _exit;
        private readonly IScopeLifetime _lifetime;

        public NextMatchSearchPresenter(ISearchView view, IMatchModel model, TableExit exit, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _exit = exit;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _model.NextMatchSearch
                .Subscribe(_view, static (search, view) => Show(search, view))
                .AddTo(_lifetime);

            _view.CancelClicked
                .Subscribe(_exit, static (_, exit) => exit.LeaveOrAskFirst())
                .AddTo(_lifetime);
        }

        private static void Show(NextMatchStage search, ISearchView view)
        {
            switch (search)
            {
                case NextMatchStage.NotSearching:
                    view.Hide();
                    break;
                case NextMatchStage.Looking:
                    view.ShowLooking();
                    break;
                case NextMatchStage.FoundPlayer:
                    view.ShowOpponent("Opponent");
                    break;
                case NextMatchStage.FoundBot:
                    view.ShowOpponent("Bot");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(search), search, null);
            }
        }
    }
}
