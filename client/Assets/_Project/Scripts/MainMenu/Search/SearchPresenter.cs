using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.UI.Search;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Search
{
    public sealed class SearchPresenter : IInitializable
    {
        private readonly ISearchView _view;
        private readonly OpponentSearch _search;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        public SearchPresenter(ISearchView view, OpponentSearch search, ITexts texts, IScopeLifetime lifetime)
        {
            _view = view;
            _search = search;
            _texts = texts;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _search.Stage
                .Subscribe(this, static (stage, presenter) => presenter.Show(stage))
                .AddTo(_lifetime);

            _view.CancelClicked
                .Subscribe(_search, static (_, search) => search.Cancel())
                .AddTo(_lifetime);
        }

        private void Show(SearchStage stage)
        {
            switch (stage)
            {
                case SearchStage.Idle:
                    _view.Hide();
                    break;
                case SearchStage.Looking:
                    _view.ShowLooking();
                    break;
                case SearchStage.FoundPlayer:
                    _view.ShowOpponent(_texts.Get(TextId.Opponent));
                    break;
                case SearchStage.FoundBot:
                    _view.ShowOpponent(_texts.Get(TextId.Bot));
                    break;
                case SearchStage.FoundWhileOffline:
                    break;
                case SearchStage.TableClosed:
                    ShowRefusal(TextId.TableClosed);
                    break;
                case SearchStage.RatingTooLow:
                    ShowRefusal(TextId.RatingTooLow);
                    break;
                case SearchStage.NotEnoughCoins:
                    ShowRefusal(TextId.NotEnoughGold);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage), stage, null);
            }
        }

        private void ShowRefusal(TextId reason) => _view.ShowRefusal(_texts.Get(reason), _texts.Get(TextId.Close));
    }
}
