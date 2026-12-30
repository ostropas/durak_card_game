using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Connection;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Payments;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Shop
{
    public sealed class ShopPresenter : IInitializable
    {
        private readonly IShopView _view;
        private readonly ShopService _shop;
        private readonly PaymentService _payments;
        private readonly IPaymentStore _store;
        private readonly LookPictures _pictures;
        private readonly LookSelection _selection;
        private readonly IProfileModel _profile;
        private readonly IConnectionStatusModel _connection;
        private readonly MainMenuNavigation _navigation;
        private readonly IWindowService _windows;
        private readonly ITexts _texts;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public ShopPresenter(
            IShopView view,
            ShopService shop,
            PaymentService payments,
            IPaymentStore store,
            LookPictures pictures,
            LookSelection selection,
            IProfileModel profile,
            IConnectionStatusModel connection,
            MainMenuNavigation navigation,
            IWindowService windows,
            ITexts texts,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _view = view;
            _shop = shop;
            _payments = payments;
            _store = store;
            _pictures = pictures;
            _selection = selection;
            _profile = profile;
            _connection = connection;
            _navigation = navigation;
            _windows = windows;
            _texts = texts;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            Observable.CombineLatest(
                    _shop.ContentOrNull,
                    _shop.IsFailing,
                    _profile.Profile,
                    _connection.Status,
                    _texts.Language,
                    static (content, _, _, _, _) => content)
                .Subscribe(this, static (content, presenter) => presenter.Show(content))
                .AddTo(_lifetime);

            _navigation.CurrentTab
                .Where(static tab => tab == MainMenuTab.Shop)
                .Subscribe(_shop, static (_, shop) => shop.Reload())
                .AddTo(_lifetime);

            _navigation.CrystalsOpened
                .Subscribe(_view, static (_, view) => view.ScrollToCrystals())
                .AddTo(_lifetime);

            _view.PackClicked
                .Select(_shop, static (index, shop) => shop.ContentOrNull.CurrentValue.CrystalPacks[index])
                .SubscribeAwait(async (pack, _) => await _payments.PayAsync(pack), AwaitOperation.Drop)
                .AddTo(_lifetime);

            _view.LookClicked
                .Subscribe(this, static (look, presenter) => presenter.OpenAsync(look).Forget())
                .AddTo(_lifetime);
        }

        private void Show(ShopContent contentOrNull)
        {
            if (contentOrNull is not { } content)
            {
                _view.ShowMessage(_texts.Get(ReasonWhyEmpty()));
                return;
            }

            _view.ShowGoods(content.CrystalPacks.Select(GoodsOf).ToArray(), GoodsOf(content.CardBacks), GoodsOf(content.Felts));
        }

        private TextId ReasonWhyEmpty() =>
            ConnectionReason.OfOrNullWhenConnected(_connection.Status.CurrentValue)
            ?? (_shop.IsFailing.CurrentValue ? TextId.ShopNotLoadedRetrying : TextId.LoadingShop);

        private PackGoods GoodsOf(ShopOffer pack) =>
            new(pack.Crystals.Value, _store.PriceOf(pack), _connection.Status.CurrentValue == ConnectionStatus.Connected);

        private IReadOnlyList<LookGoods> GoodsOf(IReadOnlyList<ShelfLook> looks) => looks.Select(GoodsOf).ToArray();

        private LookGoods GoodsOf(ShelfLook shown)
        {
            var picture = _pictures.Get(shown.Look).Picture;
            if (_profile.Profile.CurrentValue.Uses(shown.Look))
            {
                return new LookGoods(shown.Look, picture, LookState.InUse, _texts.Get(TextId.InUse), null);
            }

            return shown.IsOwned
                ? new LookGoods(shown.Look, picture, LookState.Owned, _texts.Get(TextId.Owned), null)
                : new LookGoods(shown.Look, picture, LookState.OnSale, AmountFormat.Grouped(shown.OfferOrNull.Price), shown.OfferOrNull.Currency);
        }

        private async UniTaskVoid OpenAsync(LookId look)
        {
            _selection.Select(look);
            try
            {
                await _windows.OpenAsync<LookPresenter>(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }
    }
}
