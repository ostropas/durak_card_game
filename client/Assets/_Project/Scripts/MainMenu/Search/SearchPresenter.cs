using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.UI.Search;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Search
{
    public sealed class SearchPresenter : IInitializable
    {
        private readonly ISearchView _view;
        private readonly OpponentSearch _search;
        private readonly IScopeLifetime _lifetime;

        public SearchPresenter(ISearchView view, OpponentSearch search, IScopeLifetime lifetime)
        {
            _view = view;
            _search = search;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _search.Stage
                .Subscribe(_view, static (stage, view) => Show(stage, view))
                .AddTo(_lifetime);

            _view.CancelClicked
                .Subscribe(_search, static (_, search) => search.Cancel())
                .AddTo(_lifetime);
        }

        private static void Show(SearchStage stage, ISearchView view)
        {
            switch (stage)
            {
                case SearchStage.Idle:
                    view.Hide();
                    break;
                case SearchStage.Looking:
                    view.ShowLooking();
                    break;
                case SearchStage.FoundPlayer:
                    view.ShowOpponent("Opponent");
                    break;
                case SearchStage.FoundBot:
                    view.ShowOpponent("Bot");
                    break;
                case SearchStage.FoundWhileOffline:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage), stage, null);
            }
        }
    }
}
