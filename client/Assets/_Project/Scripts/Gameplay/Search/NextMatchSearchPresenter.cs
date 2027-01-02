using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Player;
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
        private readonly IProfileModel _profile;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        public NextMatchSearchPresenter(ISearchView view, IMatchModel model, TableExit exit, IProfileModel profile, ITexts texts, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _exit = exit;
            _profile = profile;
            _texts = texts;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _profile.Profile
                .Subscribe(_view, static (profile, view) => view.SetPlayer(profile.Avatar))
                .AddTo(_lifetime);

            _model.NextMatchSearch
                .Subscribe(this, static (search, presenter) => presenter.Show(search))
                .AddTo(_lifetime);

            _view.CancelClicked
                .Subscribe(_exit, static (_, exit) => exit.LeaveOrAskFirst())
                .AddTo(_lifetime);
        }

        private void Show(NextMatchSearchState search)
        {
            switch (search.Stage)
            {
                case NextMatchStage.NotSearching:
                    _view.Hide();
                    break;
                case NextMatchStage.Looking:
                    _view.ShowLooking(canCancel: true);
                    break;
                case NextMatchStage.FoundPlayer:
                    _view.ShowOpponent(search.FoundPlayer.Nickname, search.FoundPlayer.Avatar);
                    break;
                case NextMatchStage.FoundBot:
                    _view.ShowOpponent(_texts.Get(TextId.Bot), avatarOrNullForBot: null);
                    break;
                case NextMatchStage.TableClosed:
                    ShowRefusal(TextId.TableClosed);
                    break;
                case NextMatchStage.RatingTooLow:
                    ShowRefusal(TextId.RatingTooLow);
                    break;
                case NextMatchStage.NotEnoughCoins:
                    ShowRefusal(TextId.NotEnoughGold);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(search), search.Stage, null);
            }
        }

        private void ShowRefusal(TextId reason) => _view.ShowRefusal(_texts.Get(reason), _texts.Get(TextId.MainMenu));
    }
}
