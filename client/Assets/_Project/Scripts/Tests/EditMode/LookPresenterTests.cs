using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Shop;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;
using static Durak.Client.Tests.EditMode.ShopGoods;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class LookPresenterTests
    {
        private ScopeLifetime _lifetime;
        private MainMenuNavigation _navigation;
        private FakeProfileModel _profile;
        private FakeWalletModel _wallet;
        private FakeConnectionStatus _connection;
        private FakeApiClient _api;
        private FakeWindowService _windows;
        private FakeAssetProvider _assets;
        private LookPictures _pictures;
        private LookSelection _selection;
        private ShopService _shop;
        private FakeLookView _view;
        private LookPresenter _presenter;
        private Texture2D _greenFelt;
        private Texture2D _navyFelt;
        private CompositeDisposable _untilClosed;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _navigation = new MainMenuNavigation();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1140, LookId.OnyxBack));
            _wallet = new FakeWalletModel(5000);
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _api = new FakeApiClient();
            _windows = new FakeWindowService();
            _pictures = Pictures();
            _greenFelt = new Texture2D(1, 1);
            _navyFelt = new Texture2D(1, 1);
            _assets = new FakeAssetProvider()
                .Add(_pictures.Get(LookId.GreenFelt).FeltAddress, _greenFelt)
                .Add(_pictures.Get(LookId.NavyFelt).FeltAddress, _navyFelt);
            _selection = new LookSelection();
            _view = new FakeLookView();
            var logger = new Logger(new RecordingLogHandler());
            _shop = new ShopService(_api, _connection, _pictures, TestRetries.On(new FakeTimeProvider()), logger, _lifetime);
            _shop.Initialize();
            _api.AnswerShop(Shop(LookId.EmeraldBack, LookId.OnyxBack, LookId.GreenFelt));
            _presenter = new LookPresenter(
                _view, _selection, _shop, _pictures, _profile, _wallet, _connection, _navigation, _windows, _assets, new FakeTexts(), logger);
            _untilClosed = new CompositeDisposable();
        }

        [TearDown]
        public void TearDown()
        {
            _untilClosed.Dispose();
            _lifetime.Dispose();
            _shop.Dispose();
            _navigation.Dispose();
            Object.DestroyImmediate(_greenFelt);
            Object.DestroyImmediate(_navyFelt);
        }

        [Test]
        public void ACardBack_LiesOnTheFeltInUse()
        {
            Open(LookId.WalnutBack);

            Assert.That(_view.Look, Is.EqualTo((Text(TextId.WalnutBack), LookKind.CardBack, _pictures.Get(LookId.WalnutBack).Picture)));
            Assert.That(_view.Felt, Is.SameAs(_greenFelt));
        }

        [Test]
        public void AFelt_LiesUnderTheCardBackInUse()
        {
            Open(LookId.NavyFelt);

            Assert.That(_view.Look, Is.EqualTo((Text(TextId.NavyFelt), LookKind.Felt, _pictures.Get(LookId.OnyxBack).Picture)));
            Assert.That(_view.Felt, Is.SameAs(_navyFelt));
        }

        [Test]
        public void AFeltThatLoadsAfterTheWindowClosed_IsNotShown()
        {
            var load = _assets.Defer(_pictures.Get(LookId.NavyFelt).FeltAddress);
            Open(LookId.NavyFelt);
            _untilClosed.Dispose();

            load.TrySetResult();

            Assert.That(_view.Felt, Is.Null);
        }

        [TestCase(LookId.WalnutBack, 5000, 0, LookActionKind.Buy, TextId.Buy, "5\u00A0000", Currency.Coins)]
        [TestCase(LookId.FrostBack, 0, 100, LookActionKind.Buy, TextId.Buy, "100", Currency.Crystals)]
        public void ALookThePlayerCanPayFor_IsSold(
            LookId look, int coins, int crystals, LookActionKind action, TextId title, string price, Currency currency)
        {
            _wallet.Value.Value = coins;
            _wallet.CrystalsValue.Value = crystals;

            Open(look);

            Assert.That(_view.Shown, Is.EqualTo(new LookAction(action, Text(title), price, currency)));
        }

        [Test]
        public void WithTooFewCrystals_TheButtonLeadsToTheCrystals()
        {
            _wallet.CrystalsValue.Value = 60;
            Open(LookId.FrostBack);
            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.GetCrystals, Text(TextId.GetCrystals), Text(TextId.MoreToGo, "40"))));
            var opened = 0;
            using var crystals = _navigation.CrystalsOpened.Subscribe(_ => opened++);

            _view.Action.OnNext(Unit.Default);

            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(LookPresenter) }));
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(_api.Purchases, Is.Empty);
        }

        [Test]
        public void WithTooLittleGold_NothingCanBeDoneUntilTheWalletGrows()
        {
            _wallet.Value.Value = 4999;
            Open(LookId.WalnutBack);
            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.None, Text(TextId.NotEnoughGold), Text(TextId.MoreToGo, "1"))));

            _wallet.Value.Value = 5000;

            Assert.That(_view.Shown.Kind, Is.EqualTo(LookActionKind.Buy));
        }

        [Test]
        public void Buy_AsksTheServerOnce_AndTheAnswerOfTheServerMakesTheLookOwned()
        {
            Open(LookId.WalnutBack);

            _view.Action.OnNext(Unit.Default);
            _view.Action.OnNext(Unit.Default);
            Assert.That(_api.Purchases, Is.EqualTo(new[] { new ShopPurchase(Walnut.Id) }));
            Assert.That(_view.Enabled, Is.False);

            _api.AcceptOrder();
            _wallet.Value.Value = 0;
            Assert.That(_view.Shown.Kind, Is.EqualTo(LookActionKind.Buy), "The server has not said yet what the player owns");
            _view.Action.OnNext(Unit.Default);
            _api.AnswerShop(Shop(LookId.EmeraldBack, LookId.WalnutBack));

            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.Use, Text(TextId.Use))));
            Assert.That(_view.Enabled, Is.True);
            Assert.That(_api.Purchases, Has.Count.EqualTo(1));
        }

        [Test]
        public void Use_IsDoneWhenTheProfileSaysSo()
        {
            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1140);
            Open(LookId.OnyxBack);

            _view.Action.OnNext(Unit.Default);
            _api.AcceptOrder();
            _api.AnswerShop(Shop(LookId.EmeraldBack, LookId.OnyxBack));
            Assert.That(_api.Looks, Is.EqualTo(new[] { new ChosenLook(LookId.OnyxBack) }));
            Assert.That(_view.Shown.Kind, Is.EqualTo(LookActionKind.Use));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1140, LookId.OnyxBack);

            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.None, Text(TextId.InUse))));
        }

        [Test]
        public void AnOfferThatClosedMeanwhile_IsRefusedAndTheShopIsLoadedAgain()
        {
            Open(LookId.WalnutBack);
            var requests = _api.ShopRequests;

            _view.Action.OnNext(Unit.Default);
            _api.RefuseOrder();
            Assert.That(_api.ShopRequests, Is.EqualTo(requests + 1));
            _api.AnswerShop(new ShopResponse(new[] { Frost }, new[] { LookId.EmeraldBack }));

            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.None, Text(TextId.OfferClosed))));
        }

        [Test]
        public void ARequestWithoutAnAnswer_SaysSoAndCanBeRepeated()
        {
            Open(LookId.WalnutBack);

            _view.Action.OnNext(Unit.Default);
            _api.LoseOrder();
            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.Buy, Text(TextId.Buy), Text(TextId.NoConnection))));
            Assert.That(_view.Enabled, Is.True);

            _view.Action.OnNext(Unit.Default);

            Assert.That(_api.Purchases, Has.Count.EqualTo(2));
        }

        [TestCase(ConnectionStatus.Retrying, TextId.NoConnection)]
        [TestCase(ConnectionStatus.SignedInElsewhere, TextId.SignedInElsewhere)]
        public void WithoutAConnection_TheButtonNamesTheReason(ConnectionStatus status, TextId reason)
        {
            Open(LookId.WalnutBack);

            _connection.Value.Value = status;

            Assert.That((_view.Shown.Kind, _view.Shown.Title), Is.EqualTo((LookActionKind.None, Text(reason))));
        }

        [Test]
        public void AConnectionLostDuringAPurchase_IsNamedOnTheButton()
        {
            Open(LookId.WalnutBack);
            _view.Action.OnNext(Unit.Default);
            _api.AcceptOrder();

            _connection.Value.Value = ConnectionStatus.SignedInElsewhere;

            Assert.That(_view.Shown, Is.EqualTo(new LookAction(LookActionKind.None, Text(TextId.SignedInElsewhere))));
        }

        [Test]
        public void AConnectionBackDuringAPurchase_ShowsWhatIsBeingBoughtUntilTheShopLoads()
        {
            Open(LookId.WalnutBack);
            var buy = _view.Shown;
            _view.Action.OnNext(Unit.Default);
            _api.AcceptOrder();
            _connection.Value.Value = ConnectionStatus.Retrying;
            Assert.That(_view.Shown.Title, Is.EqualTo(Text(TextId.NoConnection)));

            _connection.Value.Value = ConnectionStatus.Connected;
            _wallet.Value.Value = 0;
            Assert.That(_view.Shown, Is.EqualTo(buy));
            Assert.That(_view.Enabled, Is.False);

            _api.AnswerShop(Shop(LookId.EmeraldBack, LookId.WalnutBack));
            Assert.That(_view.Shown.Kind, Is.EqualTo(LookActionKind.Use));
        }

        [Test]
        public void APurchase_OutlivesTheWindowThatMadeIt()
        {
            Open(LookId.WalnutBack);
            var requests = _api.ShopRequests;
            _view.Action.OnNext(Unit.Default);
            _untilClosed.Dispose();

            _api.AcceptOrder();

            Assert.That(_api.ShopRequests, Is.EqualTo(requests + 1));
        }

        private void Open(LookId look)
        {
            _selection.Select(look);
            _presenter.Open(_untilClosed);
        }
    }
}
