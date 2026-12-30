using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Connection;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Shop
{
    public sealed class LookPresenter : IWindowPresenter
    {
        public const string Address = "Window_Look";

        private readonly ILookView _view;
        private readonly LookSelection _selection;
        private readonly ShopService _shop;
        private readonly LookPictures _pictures;
        private readonly IProfileModel _profile;
        private readonly IWalletModel _wallet;
        private readonly IConnectionStatusModel _connection;
        private readonly MainMenuNavigation _navigation;
        private readonly IWindowService _windows;
        private readonly IAssetProvider _assets;
        private readonly ITexts _texts;
        private readonly ILogger _logger;

        public LookPresenter(
            ILookView view,
            LookSelection selection,
            ShopService shop,
            LookPictures pictures,
            IProfileModel profile,
            IWalletModel wallet,
            IConnectionStatusModel connection,
            MainMenuNavigation navigation,
            IWindowService windows,
            IAssetProvider assets,
            ITexts texts,
            ILogger logger)
        {
            _view = view;
            _selection = selection;
            _shop = shop;
            _pictures = pictures;
            _profile = profile;
            _wallet = wallet;
            _connection = connection;
            _navigation = navigation;
            _windows = windows;
            _assets = assets;
            _texts = texts;
            _logger = logger;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            var look = _selection.Look;
            ShowOnTheTable(look, untilClosed);

            // The wallet pays before the shop says that the look is owned: until both are known the button keeps what it said.
            var isUnanswered = new ReactiveProperty<bool>().AddTo(untilClosed);
            var action = Observable.CombineLatest(
                    _shop.ContentOrNull,
                    _profile.Profile,
                    _wallet.Coins,
                    _wallet.Crystals,
                    _connection.Status,
                    _shop.IsRequesting,
                    isUnanswered,
                    static (_, _, _, _, status, isRequesting, unanswered) =>
                        (IsConnected: status == ConnectionStatus.Connected, IsRequesting: isRequesting, IsUnanswered: unanswered))
                .Scan((Shown: (LookAction)null, Connected: (LookAction)null), (last, now) =>
                {
                    if (now.IsConnected && now.IsRequesting && last.Connected != null)
                    {
                        return (last.Connected, last.Connected);
                    }

                    var current = ActionOn(look, now.IsUnanswered);
                    return (current, now.IsConnected ? current : last.Connected);
                })
                .Select(static state => state.Shown)
                .ToReadOnlyReactiveProperty()
                .AddTo(untilClosed);
            action
                .Subscribe(_view, static (current, view) => view.ShowAction(current))
                .AddTo(untilClosed);

            _shop.IsRequesting
                .Subscribe(_view, static (isRequesting, view) => view.SetActionEnabled(!isRequesting))
                .AddTo(untilClosed);

            _view.ActionClicked
                .Where(_shop, static (_, shop) => !shop.IsRequesting.CurrentValue)
                .SubscribeAwait(async (_, closed) => await ActAsync(action.CurrentValue.Kind, look, isUnanswered, closed), AwaitOperation.Drop)
                .AddTo(untilClosed);
        }

        private void ShowOnTheTable(LookId look, CompositeDisposable untilClosed)
        {
            var kind = LookRules.KindOf(look);
            var profile = _profile.Profile.CurrentValue;
            var cardBack = kind == LookKind.CardBack ? look : profile.CardBack;
            var felt = kind == LookKind.Felt ? look : profile.Felt;
            _view.ShowLook(_texts.Get(_pictures.Get(look).Name), kind, _pictures.Get(cardBack).Picture);
            _view.ShowFelt(null);

            var closing = new CancellationDisposable().AddTo(untilClosed);
            LoadFeltAsync(felt, closing.Token).Forget();
        }

        private async UniTaskVoid LoadFeltAsync(LookId felt, CancellationToken closed)
        {
            try
            {
                var texture = await _assets.LoadAsync<Texture2D>(_pictures.Get(felt).FeltAddress, closed);
                closed.ThrowIfCancellationRequested();
                _view.ShowFelt(texture);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        private LookAction ActionOn(LookId look, bool isUnanswered)
        {
            if (_profile.Profile.CurrentValue.Uses(look))
            {
                return new LookAction(LookActionKind.None, _texts.Get(TextId.InUse));
            }

            var status = _connection.Status.CurrentValue;
            if (status is ConnectionStatus.Connecting or ConnectionStatus.Retrying)
            {
                return new LookAction(LookActionKind.None, _texts.Get(TextId.NoConnection), _texts.Get(TextId.Reconnecting));
            }

            if (ConnectionReason.OfOrNullWhenConnected(status) is { } reason)
            {
                return new LookAction(LookActionKind.None, _texts.Get(reason));
            }

            return _shop.ContentOrNull.CurrentValue.FindOrNull(look) switch
            {
                null => new LookAction(LookActionKind.None, _texts.Get(TextId.OfferClosed)),
                { IsOwned: true } => new LookAction(LookActionKind.Use, _texts.Get(TextId.Use), isUnanswered ? _texts.Get(TextId.NoConnection) : string.Empty),
                var shown => ActionOn(shown.OfferOrNull, isUnanswered)
            };
        }

        private LookAction ActionOn(ShopOffer offer, bool isUnanswered)
        {
            var paysWithCrystals = offer.Currency == Currency.Crystals;
            var balance = (paysWithCrystals ? _wallet.Crystals : _wallet.Coins).CurrentValue;
            if (balance < offer.Price)
            {
                var missing = _texts.Get(TextId.MoreToGo, AmountFormat.Grouped(offer.Price - balance));
                return paysWithCrystals
                    ? new LookAction(LookActionKind.GetCrystals, _texts.Get(TextId.GetCrystals), missing)
                    : new LookAction(LookActionKind.None, _texts.Get(TextId.NotEnoughGold), missing);
            }

            return isUnanswered
                ? new LookAction(LookActionKind.Buy, _texts.Get(TextId.Buy), _texts.Get(TextId.NoConnection))
                : new LookAction(LookActionKind.Buy, _texts.Get(TextId.Buy), AmountFormat.Grouped(offer.Price), offer.Currency);
        }

        private async UniTask ActAsync(LookActionKind action, LookId look, ReactiveProperty<bool> isUnanswered, CancellationToken closed)
        {
            switch (action)
            {
                case LookActionKind.Use:
                    isUnanswered.Value = false;
                    isUnanswered.Value = await _shop.UseAsync(look).AttachExternalCancellation(closed) == RequestOutcome.Unanswered;
                    break;
                case LookActionKind.Buy:
                    isUnanswered.Value = false;
                    var offer = _shop.ContentOrNull.CurrentValue.FindOrNull(look).OfferOrNull;
                    isUnanswered.Value = await _shop.BuyAsync(offer).AttachExternalCancellation(closed) == RequestOutcome.Unanswered;
                    break;
                case LookActionKind.GetCrystals:
                    _windows.Close<LookPresenter>();
                    _navigation.OpenCrystals();
                    break;
            }
        }
    }
}
