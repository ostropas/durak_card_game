using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Payments;
using Durak.Client.MainMenu.Shop;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using NUnit.Framework;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;
using static Durak.Client.Tests.EditMode.ShopGoods;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ShopPresenterTests
    {
        private ScopeLifetime _lifetime;
        private MainMenuNavigation _navigation;
        private FakeProfileModel _profile;
        private FakeConnectionStatus _connection;
        private FakeApiClient _api;
        private FakeTimeProvider _time;
        private FakeWindowService _windows;
        private FakePaymentStore _store;
        private LookPictures _pictures;
        private LookSelection _selection;
        private ShopService _shop;
        private PaymentService _payments;
        private FakeShopView _view;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _navigation = new MainMenuNavigation();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1140));
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _api = new FakeApiClient();
            _time = new FakeTimeProvider();
            _windows = new FakeWindowService();
            _store = new FakePaymentStore();
            _pictures = Pictures();
            _selection = new LookSelection();
            _view = new FakeShopView();
            var logger = new Logger(new RecordingLogHandler());
            _shop = new ShopService(_api, _connection, _pictures, TestRetries.On(_time), logger, _lifetime);
            _shop.Initialize();
            _payments = new PaymentService(_store, _api, _connection, _windows, TestRetries.On(_time), logger, _lifetime);
            new ShopPresenter(
                _view, _shop, _payments, _store, _pictures, _selection, _profile, _connection, _navigation, _windows, new FakeTexts(), logger, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _payments.Dispose();
            _shop.Dispose();
            _navigation.Dispose();
        }

        [Test]
        public void ThreeShelves_ShowTheOffersInTheServersOrder()
        {
            _api.AnswerShop(Shop());

            Assert.That(
                _view.ShownPacks,
                Is.EqualTo(new[] { new PackGoods(100, "price of crystals_small", true), new PackGoods(1200, "price of crystals_large", true) }));
            Assert.That(
                _view.CardBacks,
                Is.EqualTo(new[]
                {
                    new LookGoods(LookId.WalnutBack, _pictures.Get(LookId.WalnutBack).Picture, LookState.OnSale, "5\u00A0000", Currency.Coins),
                    new LookGoods(LookId.FrostBack, _pictures.Get(LookId.FrostBack).Picture, LookState.OnSale, "100", Currency.Crystals)
                }));
            Assert.That(_view.Felts.Select(look => look.Look), Is.EqualTo(new[] { LookId.NavyFelt }));
        }

        [Test]
        public void AnOwnedLook_StaysOnItsShelfAfterItsOfferClosed()
        {
            _api.AnswerShop(Shop(LookId.OnyxBack, LookId.EmeraldBack, LookId.FrostBack));

            Assert.That(
                _view.CardBacks.Select(look => (look.Look, look.State, look.Tag)),
                Is.EqualTo(new[]
                {
                    (LookId.EmeraldBack, LookState.InUse, Text(TextId.InUse)),
                    (LookId.OnyxBack, LookState.Owned, Text(TextId.Owned)),
                    (LookId.WalnutBack, LookState.OnSale, "5\u00A0000"),
                    (LookId.FrostBack, LookState.Owned, Text(TextId.Owned))
                }));
        }

        [Test]
        public void TheLookInUse_FollowsTheProfile()
        {
            _api.AnswerShop(Shop(LookId.EmeraldBack, LookId.FrostBack));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1140, LookId.FrostBack);

            Assert.That(
                _view.CardBacks.ToDictionary(look => look.Look, look => look.State),
                Is.EquivalentTo(new Dictionary<LookId, LookState>
                {
                    [LookId.EmeraldBack] = LookState.Owned,
                    [LookId.WalnutBack] = LookState.OnSale,
                    [LookId.FrostBack] = LookState.InUse
                }));
        }

        [Test]
        public void AnOfferTheClientCannotShow_IsLeftOut()
        {
            var unknownLook = new ShopOffer("unknown_look", Currency.Coins, 10, null, (LookId)99);
            var unknownCurrency = new ShopOffer("unknown_currency", (Currency)99, 10, null, LookId.OnyxBack);
            var nothing = new ShopOffer("nothing", Currency.Money, 10, null, null);

            _api.AnswerShop(new ShopResponse(new[] { unknownLook, unknownCurrency, nothing, SmallPack, Frost }, new[] { (LookId)199 }));

            Assert.That(_view.ShownPacks.Select(pack => pack.Crystals), Is.EqualTo(new[] { SmallPack.Crystals.Value }));
            Assert.That(_view.CardBacks.Select(look => look.Look), Is.EqualTo(new[] { LookId.FrostBack }));
            Assert.That(_view.Felts, Is.Empty);
        }

        [Test]
        public void BeforeTheFirstAnswer_TheShopSaysWhatItWaitsFor()
        {
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.LoadingShop)));

            _api.FailShop();
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.ShopNotLoadedRetrying)));

            _time.Advance(TestRetries.FirstPause);
            _connection.Value.Value = ConnectionStatus.Retrying;
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.NoConnectionRetrying)));

            _connection.Value.Value = ConnectionStatus.Connected;
            _api.AnswerShop(Shop());
            Assert.That(_view.Message, Is.Null);
        }

        [Test]
        public void AFailedLoad_IsRepeatedAfterADelay()
        {
            _api.FailShop();
            Assert.That(_api.ShopRequests, Is.EqualTo(1));

            _time.Advance(TestRetries.FirstPause);

            Assert.That(_api.ShopRequests, Is.EqualTo(2));
        }

        [Test]
        public void WithoutAConnection_TheGoodsStayAndThePacksCannotBeBought()
        {
            _api.AnswerShop(Shop());

            _connection.Value.Value = ConnectionStatus.Retrying;

            Assert.That(_view.Message, Is.Null);
            Assert.That(_view.ShownPacks.Select(pack => pack.IsAvailable), Is.EqualTo(new[] { false, false }));
        }

        [Test]
        public void OpeningTheTab_LoadsTheShopAgain()
        {
            _api.AnswerShop(Shop());

            _navigation.Open(MainMenuTab.Shop);

            Assert.That(_api.ShopRequests, Is.EqualTo(2));
        }

        [Test]
        public void ThePlusOfTheCrystals_ScrollsToTheirShelf()
        {
            _navigation.Open(MainMenuTab.Shop);
            Assert.That(_view.ScrollsToCrystals, Is.Zero);

            _navigation.OpenCrystals();

            Assert.That(_view.ScrollsToCrystals, Is.EqualTo(1));
        }

        [Test]
        public void ATapOnALook_OpensItsWindow()
        {
            _api.AnswerShop(Shop());

            _view.Looks.OnNext(LookId.NavyFelt);

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(LookPresenter) }));
            Assert.That(_selection.Look, Is.EqualTo(LookId.NavyFelt));
        }

        [Test]
        public void ATapOnAPack_PaysForIt_AndASecondTapDoesNotPayTwice()
        {
            _api.AnswerShop(Shop());

            _view.Packs.OnNext(1);
            _view.Packs.OnNext(1);
            Assert.That(_store.AskedFor, Is.EqualTo(new[] { LargePack }));

            _store.Cancel();
            _view.Packs.OnNext(0);
            Assert.That(_store.AskedFor, Is.EqualTo(new[] { LargePack, SmallPack }));
        }

        [Test]
        public void APackCanBeBought_WhileTheFirstRequestOfAPaidOneStillHangs()
        {
            _api.AnswerShop(Shop());
            _payments.Initialize();
            _view.Packs.OnNext(1);
            _store.Pay(new StorePayment(PaymentStore.Test, "proof 1"));
            _connection.Value.Value = ConnectionStatus.Retrying;
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.AcceptOrder();
            Assert.That(_payments.StateOrNull.CurrentValue.Stage, Is.EqualTo(PaymentStage.Added));

            _view.Packs.OnNext(0);

            Assert.That(_store.AskedFor, Is.EqualTo(new[] { LargePack, SmallPack }));
        }
    }
}
