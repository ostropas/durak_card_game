using System;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using R3;

namespace Durak.Client.MainMenu.Play
{
    public sealed class TableAccess
    {
        private readonly TableCatalog _catalog;
        private readonly IProfileModel _profile;
        private readonly IWalletModel _wallet;
        private readonly IConnectionStatusModel _connection;
        private readonly ITexts _texts;

        public TableAccess(TableCatalog catalog, IProfileModel profile, IWalletModel wallet, IConnectionStatusModel connection, ITexts texts)
        {
            _catalog = catalog;
            _profile = profile;
            _wallet = wallet;
            _connection = connection;
            _texts = texts;
        }

        public Observable<Unit> Changed => Observable.CombineLatest(
            _catalog.Tables,
            _catalog.IsFailing,
            _profile.Profile,
            _wallet.Coins,
            _connection.Status,
            _texts.Language,
            static (_, _, _, _, _, _) => Unit.Default);

        private int Rating => _profile.Profile.CurrentValue.Rating;
        private long Coins => _wallet.Coins.CurrentValue;

        public bool IsLocked(CatalogTable table) => Rating < table.MinRating;

        public bool IsWithinReach(CatalogTable table) => !IsLocked(table) && Coins >= table.Entry;

        public PlayOffer OfferAt(CatalogTable table)
        {
            if (ConnectionReasonOrNull() is { } reason)
            {
                return PlayOffer.Unavailable(reason);
            }

            var entry = AmountFormat.Grouped(table.Entry);
            if (table.MinRating is { } minRating && Rating < minRating)
            {
                return PlayOffer.Unavailable(
                    _texts.Get(TextId.OpensAtRating, AmountFormat.Grouped(minRating)),
                    _texts.Get(TextId.RatingToGo, AmountFormat.Grouped(minRating - Rating), entry));
            }

            if (Coins < table.Entry)
            {
                return PlayOffer.Unavailable(_texts.Get(TextId.NotEnoughGold), _texts.Get(TextId.WinMoreGold, entry));
            }

            return PlayOffer.Available(table.Entry == 0 ? _texts.Get(TextId.FreeEntry) : _texts.Get(TextId.EntryGold, entry));
        }

        public string ReasonAgainstEveryTableOrNull()
        {
            if (ConnectionReasonOrNull() is { } reason)
            {
                return reason;
            }

            if (_catalog.Tables.CurrentValue.Count > 0)
            {
                return null;
            }

            return _texts.Get(_catalog.IsFailing.CurrentValue ? TextId.NoTablesRetrying : TextId.LoadingTables);
        }

        private string ConnectionReasonOrNull()
        {
            var status = _connection.Status.CurrentValue;
            return status == ConnectionStatus.Connected ? null : _texts.Get(Reason(status));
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
