using System;
using System.Collections.Generic;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.Root.Tutorial;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;

namespace Durak.Client.Tests.EditMode
{
    public sealed class HomePresenterTests
    {
        private const int Free = 0;
        private const int Cheap = 1;
        private const int Rated = 2;

        private static readonly CatalogTable FreeTable = new(Id: 2, Entry: 0, Prize: 10, MinRating: null);
        private static readonly CatalogTable CheapTable = new(Id: 5, Entry: 200, Prize: 350, MinRating: null);
        private static readonly CatalogTable RatedTable = new(Id: 9, Entry: 1500, Prize: 2800, MinRating: 1200);

        private static readonly Dictionary<ConnectionStatus, TextId> Reasons = new()
        {
            [ConnectionStatus.Connecting] = TextId.Connecting,
            [ConnectionStatus.Retrying] = TextId.NoConnectionRetrying,
            [ConnectionStatus.SignInFailed] = TextId.SignInFailed,
            [ConnectionStatus.UpdateRequired] = TextId.UpdateRequired,
            [ConnectionStatus.SignedInElsewhere] = TextId.SignedInElsewhere,
        };

        private ScopeLifetime _lifetime;
        private FakeProfileModel _profile;
        private FakeWalletModel _wallet;
        private FakeConnectionStatus _connection;
        private FakeRealtimeClient _client;
        private FakeApiClient _api;
        private FakeTimeProvider _time;
        private TableCatalog _catalog;
        private OpponentSearch _search;
        private TutorialModel _tutorial;
        private FakeTexts _texts;
        private LookPictures _pictures;
        private FakeHomeView _view;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1140));
            _wallet = new FakeWalletModel(2000);
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _client = new FakeRealtimeClient();
            _api = new FakeApiClient();
            _time = new FakeTimeProvider();
            _catalog = new TableCatalog(_api, _connection, TestRetries.On(_time), _time, new Logger(new RecordingLogHandler()), _lifetime);
            _catalog.Initialize();
            _search = new OpponentSearch(_client, _connection, new FakeSceneNavigation(), _time, _lifetime);
            _search.Initialize();
            _tutorial = new TutorialModel(_client, _lifetime);
            _tutorial.Initialize();
            _texts = new FakeTexts();
            _pictures = ShopGoods.Pictures();
            _view = new FakeHomeView();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _search.Dispose();
            _tutorial.Dispose();
            _catalog.Dispose();
        }

        [TestCase(1200, 1500, Rated)]
        [TestCase(1199, 1500, Cheap)]
        [TestCase(1200, 1499, Cheap)]
        [TestCase(1200, 199, Free)]
        public void OpensAtTheDearestTableWithinReach(int rating, int coins, int expected)
        {
            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, rating);
            _wallet.Value.Value = coins;

            Initialize();

            Assert.That(_view.OpenedAt, Is.EqualTo(expected));
        }

        [Test]
        public void OfferedTutorial_OpensTheMenuAtTheFreeTableAndPlaysThere()
        {
            Welcome(isNewcomer: true);
            Initialize();
            Assert.That(_view.OpenedAt, Is.EqualTo(Free));

            _view.Play.OnNext(Unit.Default);

            Assert.That(_client.Sent[^1], Is.EqualTo((MessageType.QueueJoin, (object)new QueueJoin(FreeTable.Id, WantsTutorial: true))));
        }

        [Test]
        public void TutorialOfferedOverAnotherTable_TurnsToTheFreeOne()
        {
            Initialize();
            Assert.That(_view.OpenedAt, Is.EqualTo(Cheap));
            Assert.That(_view.TurnedTo, Is.Empty);

            Welcome(isNewcomer: true);

            Assert.That(_view.TurnedTo, Is.EqualTo(new[] { Free }));
        }

        [Test]
        public void SkippedTutorial_LeavesAnOrdinaryGameAtTheFreeTable()
        {
            Welcome(isNewcomer: true);
            Initialize();

            _tutorial.SkipUntilNextLaunch();
            _view.Play.OnNext(Unit.Default);

            Assert.That(_client.Sent[^1], Is.EqualTo((MessageType.QueueJoin, (object)new QueueJoin(FreeTable.Id))));
        }

        [Test]
        public void ShowsEveryPrizeAndLocksATableUntilTheRatingOpensIt()
        {
            Initialize();
            Assert.That(_view.Tables[Free], Is.EqualTo((10L, false)));
            Assert.That(_view.Tables[Cheap], Is.EqualTo((350L, false)));
            Assert.That(_view.Tables[Rated], Is.EqualTo((2800L, true)));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1200);

            Assert.That(_view.Tables[Rated], Is.EqualTo((2800L, false)));
        }

        [Test]
        public void TheCardsAreTurnedWithTheBackInUse()
        {
            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1140, cardBack: LookId.WalnutBack);
            Initialize();
            Assert.That(_view.CardBacks[Rated], Is.SameAs(_pictures.Get(LookId.WalnutBack).Picture));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1140, cardBack: LookId.FrostBack);

            Assert.That(_view.CardBacks[Rated], Is.SameAs(_pictures.Get(LookId.FrostBack).Picture));
        }

        [Test]
        public void TheButtonNamesTheEntryOfTheTableTurnedTo()
        {
            Initialize();
            Assert.That(_view.Available, Is.True);
            Assert.That(_view.Entry, Is.EqualTo(Text(TextId.EntryGold, "200")));

            _view.Requests.OnNext(Free);

            Assert.That(_view.TurnedTo, Is.EqualTo(new[] { Free }));
            Assert.That(_view.Available, Is.True);
            Assert.That(_view.Entry, Is.EqualTo(Text(TextId.FreeEntry)));
        }

        [Test]
        public void ALockedTableSaysHowMuchRatingIsMissing()
        {
            Initialize();

            _view.Requests.OnNext(Rated);

            Assert.That(_view.Available, Is.False);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.OpensAtRating, "1\u00A0200")));
            Assert.That(_view.Detail, Is.EqualTo(Text(TextId.RatingToGo, "60", "1\u00A0500")));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1200);

            Assert.That(_view.Available, Is.True);
        }

        [Test]
        public void ATableTheGoldDoesNotCoverIsUnavailableUntilItDoes()
        {
            Initialize();

            _wallet.Value.Value = 199;

            Assert.That(_view.Available, Is.False);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NotEnoughGold)));
            Assert.That(_view.Detail, Is.EqualTo(Text(TextId.WinMoreGold, "200")));

            _wallet.Value.Value = 200;

            Assert.That(_view.Available, Is.True);
        }

        [Test]
        public void EveryLostConnectionNamesItsOwnReason()
        {
            Initialize();

            foreach (ConnectionStatus status in Enum.GetValues(typeof(ConnectionStatus)))
            {
                _connection.Value.Value = status;

                Assert.That(_view.Available, Is.EqualTo(status == ConnectionStatus.Connected), status.ToString());
                if (status != ConnectionStatus.Connected)
                {
                    Assert.That(_view.Reason, Is.EqualTo(Text(Reasons[status])), status.ToString());
                    Assert.That(_view.Detail, Is.Empty, status.ToString());
                }
            }
        }

        [Test]
        public void TheConnectionIsNamedBeforeTheRatingAndTheRatingBeforeTheGold()
        {
            Initialize();
            _connection.Value.Value = ConnectionStatus.Retrying;
            _wallet.Value.Value = 1499;
            _view.Requests.OnNext(Rated);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NoConnectionRetrying)));

            _connection.Value.Value = ConnectionStatus.Connected;
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.OpensAtRating, "1\u00A0200")));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1200);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NotEnoughGold)));

            _wallet.Value.Value = 1500;
            Assert.That(_view.Available, Is.True);
        }

        [Test]
        public void PlayJoinsTheTableTurnedTo()
        {
            Initialize();
            _view.Requests.OnNext(Free);

            _view.Play.OnNext(Unit.Default);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(FreeTable.Id)) }));
        }

        [Test]
        public void WithoutTables_SaysWhyAndShowsThemOnceTheyLoad()
        {
            OpenTheMenu();
            Assert.That(_view.TableCount, Is.Zero);
            Assert.That(_view.Available, Is.False);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.LoadingTables)));

            _api.Fail();
            Assert.That(_view.Available, Is.False);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NoTablesRetrying)));

            _time.Advance(TestRetries.FirstPause);
            _api.Answer(FreeTable, CheapTable, RatedTable);

            Assert.That(_view.TableCount, Is.EqualTo(3));
            Assert.That(_view.OpenedAt, Is.EqualTo(Cheap));
            Assert.That(_view.Entry, Is.EqualTo(Text(TextId.EntryGold, "200")));
        }

        [Test]
        public void WithoutTables_TheConnectionIsNamedFirst()
        {
            OpenTheMenu();

            _connection.Value.Value = ConnectionStatus.Retrying;

            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NoConnectionRetrying)));
        }

        [Test]
        public void AReloadWithMoreTables_KeepsTheTableTurnedTo()
        {
            Initialize();
            _view.Requests.OnNext(Rated);

            _api.Answer(FreeTable, new CatalogTable(Id: 3, Entry: 100, Prize: 180, MinRating: null), CheapTable, RatedTable);

            Assert.That(_view.TableCount, Is.EqualTo(4));
            Assert.That(_view.Tables[1], Is.EqualTo((180L, false)));
            Assert.That(_view.Tables[3], Is.EqualTo((2800L, true)));
            Assert.That(_view.OpenedAt, Is.EqualTo(3));
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.OpensAtRating, "1\u00A0200")));
        }

        [Test]
        public void AReloadWithoutTheTableTurnedTo_OpensAtTheDearestWithinReach()
        {
            Initialize();
            Assert.That(_view.OpenedAt, Is.EqualTo(Cheap));

            _api.Answer(FreeTable, RatedTable);

            Assert.That(_view.TableCount, Is.EqualTo(2));
            Assert.That(_view.OpenedAt, Is.EqualTo(0));
            Assert.That(_view.Entry, Is.EqualTo(Text(TextId.FreeEntry)));
            _view.Play.OnNext(Unit.Default);
            Assert.That(_client.Sent[^1].Message, Is.EqualTo(new QueueJoin(FreeTable.Id)));
        }

        [Test]
        public void LoadsTheTablesAgainWhenTheMenuOpens()
        {
            _api.Answer(FreeTable, CheapTable, RatedTable);
            var requests = _api.Requests;

            OpenTheMenu();

            Assert.That(_api.Requests, Is.EqualTo(requests + 1));
            Assert.That(_view.TableCount, Is.EqualTo(3), "the last tables stay while they load");
        }

        [TestCase(QueueRefusalReason.TableClosed, 1)]
        [TestCase(QueueRefusalReason.RatingTooLow, 1)]
        [TestCase(QueueRefusalReason.NotEnoughCoins, 0)]
        public void ARefusedJoin_LoadsTheTablesAgainOnlyWhenTheyMayHaveChanged(QueueRefusalReason reason, int reloads)
        {
            Initialize();
            _view.Play.OnNext(Unit.Default);
            var requests = _api.Requests;

            _client.Receive(MessageType.QueueRefused, new QueueRefused(reason), _client.LastRequestId);

            Assert.That(_api.Requests, Is.EqualTo(requests + reloads));
        }

        [Test]
        public void FollowsALanguageSwitch()
        {
            Initialize();

            _texts.SelectNext();

            Assert.That(_view.Entry, Is.EqualTo(In(NextLanguage, TextId.EntryGold, "200")));
        }

        [Test]
        public void StopsListeningWhenTheScopeEnds()
        {
            Initialize();

            _lifetime.Dispose();
            _connection.Value.Value = ConnectionStatus.Retrying;
            _view.Requests.OnNext(Free);
            _view.Play.OnNext(Unit.Default);

            Assert.That(_view.Available, Is.True);
            Assert.That(_view.TurnedTo, Is.Empty);
            Assert.That(_search.State.CurrentValue.Stage, Is.Not.EqualTo(SearchStage.Looking));
        }

        private void Welcome(bool isNewcomer) =>
            _client.Receive(MessageType.Welcome, new Welcome(Guid.Empty, ActiveMatchId: null, isNewcomer));

        private void Initialize()
        {
            _api.Answer(FreeTable, CheapTable, RatedTable);
            OpenTheMenu();
        }

        private void OpenTheMenu()
        {
            var access = new TableAccess(_catalog, _profile, _wallet, _connection, _texts);
            new HomePresenter(_view, _catalog, access, _search, _tutorial, _profile, _pictures, _lifetime).Initialize();
        }
    }
}
