using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Player;
using Durak.Client.UI.Search;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Search
{
    public sealed class SearchPresenter : IInitializable
    {
        private readonly ISearchView _view;
        private readonly OpponentSearch _search;
        private readonly IProfileModel _profile;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        public SearchPresenter(ISearchView view, OpponentSearch search, IProfileModel profile, ITexts texts, IScopeLifetime lifetime)
        {
            _view = view;
            _search = search;
            _profile = profile;
            _texts = texts;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _profile.Profile
                .Subscribe(_view, static (profile, view) => view.SetPlayer(profile.Avatar))
                .AddTo(_lifetime);

            _search.State
                .Subscribe(this, static (search, presenter) => presenter.Show(search))
                .AddTo(_lifetime);

            _view.CancelClicked
                .Subscribe(_search, static (_, search) => search.Cancel())
                .AddTo(_lifetime);
        }

        private void Show(SearchState search)
        {
            switch (search.Stage)
            {
                case SearchStage.Idle:
                    _view.Hide();
                    break;
                case SearchStage.Looking:
                    _view.ShowLooking(canCancel: !search.IsForTutorial);
                    break;
                case SearchStage.FoundPlayer:
                    _view.ShowOpponent(search.FoundPlayer.Nickname, search.FoundPlayer.Avatar);
                    break;
                case SearchStage.FoundBot:
                    _view.ShowOpponent(_texts.Get(TextId.Bot), avatarOrNullForBot: null);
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
                    throw new ArgumentOutOfRangeException(nameof(search), search.Stage, null);
            }
        }

        private void ShowRefusal(TextId reason) => _view.ShowRefusal(_texts.Get(reason), _texts.Get(TextId.Close));
    }
}
