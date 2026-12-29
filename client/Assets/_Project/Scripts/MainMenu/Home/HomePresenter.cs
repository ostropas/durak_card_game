using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using Durak.Client.UI.Widgets;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Home
{
    public sealed class HomePresenter : IInitializable
    {
        private readonly IHomeView _view;
        private readonly TableCatalog _catalog;
        private readonly IProfileModel _profile;
        private readonly IWalletModel _wallet;
        private readonly IConnectionStatusModel _connection;
        private readonly OpponentSearch _search;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        private int _shown;

        public HomePresenter(
            IHomeView view,
            TableCatalog catalog,
            IProfileModel profile,
            IWalletModel wallet,
            IConnectionStatusModel connection,
            OpponentSearch search,
            ITexts texts,
            IScopeLifetime lifetime)
        {
            _view = view;
            _catalog = catalog;
            _profile = profile;
            _wallet = wallet;
            _connection = connection;
            _search = search;
            _texts = texts;
            _lifetime = lifetime;
        }

        private int Rating => _profile.Profile.CurrentValue.Rating;
        private long Coins => _wallet.Coins.CurrentValue;

        public void Initialize()
        {
            _shown = DearestWithinReach();
            _view.OpenAt(_shown);

            Observable.CombineLatest(
                    _profile.Profile,
                    _wallet.Coins,
                    _connection.Status,
                    _texts.Language,
                    static (_, _, _, _) => Unit.Default)
                .Subscribe(this, static (_, presenter) => presenter.Show())
                .AddTo(_lifetime);

            _view.TableRequested
                .Subscribe(this, static (index, presenter) => presenter.TurnTo(index))
                .AddTo(_lifetime);

            _view.PlayClicked
                .Subscribe(_search, static (_, search) => search.Start())
                .AddTo(_lifetime);
        }

        private int DearestWithinReach()
        {
            var index = _catalog.Tables.Count - 1;
            while (index > 0 && (IsLocked(_catalog.Tables[index]) || Coins < _catalog.Tables[index].Entry))
            {
                index--;
            }

            return index;
        }

        private void TurnTo(int index)
        {
            _shown = index;
            _view.TurnTo(index);
            ShowPlay(_catalog.Tables[index]);
        }

        private void Show()
        {
            for (var i = 0; i < _catalog.Tables.Count; i++)
            {
                var table = _catalog.Tables[i];
                _view.ShowTable(i, table.Prize, IsLocked(table));
            }

            ShowPlay(_catalog.Tables[_shown]);
        }

        private bool IsLocked(TableOffer table) => Rating < table.OpeningRating;

        private void ShowPlay(TableOffer table)
        {
            var status = _connection.Status.CurrentValue;
            if (status != ConnectionStatus.Connected)
            {
                _view.ShowUnavailable(_texts.Get(Reason(status)), string.Empty);
                return;
            }

            var entry = AmountFormat.Grouped(table.Entry);
            if (IsLocked(table))
            {
                _view.ShowUnavailable(
                    _texts.Get(TextId.OpensAtRating, AmountFormat.Grouped(table.OpeningRating)),
                    _texts.Get(TextId.RatingToGo, AmountFormat.Grouped(table.OpeningRating - Rating), entry));
                return;
            }

            if (Coins < table.Entry)
            {
                _view.ShowUnavailable(_texts.Get(TextId.NotEnoughGold), _texts.Get(TextId.WinMoreGold, entry));
                return;
            }

            _view.ShowPlay(table.Entry == 0 ? _texts.Get(TextId.FreeEntry) : _texts.Get(TextId.EntryGold, entry));
        }

        private static TextId Reason(ConnectionStatus status) => status switch
        {
            ConnectionStatus.Connecting => TextId.Connecting,
            ConnectionStatus.Retrying => TextId.NoConnectionRetrying,
            ConnectionStatus.SignInFailed => TextId.SignInFailed,
            ConnectionStatus.UpdateRequired => TextId.UpdateRequired,
            ConnectionStatus.SignedInElsewhere => TextId.SignedInElsewhere,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
    }
}
