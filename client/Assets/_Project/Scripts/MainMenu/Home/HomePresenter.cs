using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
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

        private IReadOnlyList<CatalogTable> _tables;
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
            Observable.CombineLatest(
                    _catalog.Tables,
                    _catalog.IsFailing,
                    _profile.Profile,
                    _wallet.Coins,
                    _connection.Status,
                    _texts.Language,
                    static (tables, _, _, _, _, _) => tables)
                .Subscribe(this, static (tables, presenter) => presenter.Show(tables))
                .AddTo(_lifetime);

            _view.TableRequested
                .Subscribe(this, static (index, presenter) => presenter.TurnTo(index))
                .AddTo(_lifetime);

            _view.PlayClicked
                .Subscribe(this, static (_, presenter) => presenter._search.Start(presenter._tables[presenter._shown].Id))
                .AddTo(_lifetime);

            _search.State
                .Where(static search => search.Stage is SearchStage.TableClosed or SearchStage.RatingTooLow)
                .Subscribe(_catalog, static (_, catalog) => catalog.Reload())
                .AddTo(_lifetime);

            _catalog.Reload();
        }

        private void Show(IReadOnlyList<CatalogTable> tables)
        {
            if (tables != _tables)
            {
                LayOut(tables);
            }

            for (var i = 0; i < tables.Count; i++)
            {
                _view.ShowTable(i, tables[i].Prize, IsLocked(tables[i]));
            }

            ShowPlay();
        }

        private void LayOut(IReadOnlyList<CatalogTable> tables)
        {
            var shownBefore = _tables?.ElementAtOrDefault(_shown)?.Id;
            _tables = tables;
            _view.SetTableCount(tables.Count);
            if (tables.Count == 0)
            {
                return;
            }

            _shown = IndexOf(shownBefore) ?? DearestWithinReach();
            _view.OpenAt(_shown);
        }

        private int? IndexOf(int? tableId)
        {
            for (var i = 0; i < _tables.Count; i++)
            {
                if (_tables[i].Id == tableId)
                {
                    return i;
                }
            }

            return null;
        }

        private int DearestWithinReach()
        {
            var index = _tables.Count - 1;
            while (index > 0 && (IsLocked(_tables[index]) || Coins < _tables[index].Entry))
            {
                index--;
            }

            return index;
        }

        private void TurnTo(int index)
        {
            _shown = index;
            _view.TurnTo(index);
            ShowPlay();
        }

        private bool IsLocked(CatalogTable table) => Rating < table.MinRating;

        private void ShowPlay()
        {
            var status = _connection.Status.CurrentValue;
            if (status != ConnectionStatus.Connected)
            {
                _view.ShowUnavailable(_texts.Get(Reason(status)), string.Empty);
                return;
            }

            if (_tables.Count == 0)
            {
                var reason = _catalog.IsFailing.CurrentValue ? TextId.NoTablesRetrying : TextId.LoadingTables;
                _view.ShowUnavailable(_texts.Get(reason), string.Empty);
                return;
            }

            ShowPlay(_tables[_shown]);
        }

        private void ShowPlay(CatalogTable table)
        {
            var entry = AmountFormat.Grouped(table.Entry);
            if (table.MinRating is { } minRating && Rating < minRating)
            {
                _view.ShowUnavailable(
                    _texts.Get(TextId.OpensAtRating, AmountFormat.Grouped(minRating)),
                    _texts.Get(TextId.RatingToGo, AmountFormat.Grouped(minRating - Rating), entry));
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
