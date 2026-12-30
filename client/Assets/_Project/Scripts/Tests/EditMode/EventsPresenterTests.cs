using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Events;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;
using MessageType = Durak.Contracts.MessageType;
using static Durak.Client.Tests.EditMode.FakeTexts;

namespace Durak.Client.Tests.EditMode
{
    public sealed class EventsPresenterTests
    {
        private const int Day = 86400;
        private const int Hour = 3600;

        private static CatalogTable FreeTable => new(Id: 2, Entry: 0, Prize: 10, MinRating: null);
        private static CatalogTable PaidTable => new(Id: 7, Entry: 1500, Prize: 2800, MinRating: null);
        private static CatalogTable RatedTable => new(Id: 9, Entry: 1500, Prize: 2800, MinRating: 1200);
        private static CatalogTable[] Tables => new[] { FreeTable };

        private ScopeLifetime _lifetime;
        private MainMenuNavigation _navigation;
        private FakeProfileModel _profile;
        private FakeWalletModel _wallet;
        private FakeConnectionStatus _connection;
        private FakeRealtimeClient _client;
        private FakeApiClient _api;
        private FakeTimeProvider _time;
        private TableCatalog _catalog;
        private OpponentSearch _search;
        private EventLooks _looks;
        private FakeTexts _texts;
        private FakeEventsView _view;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _navigation = new MainMenuNavigation();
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
            _looks = AssetDatabase.LoadAssetAtPath<EventLooks>("Assets/_Project/Configs/UI/EventLooks.asset");
            _texts = new FakeTexts();
            _view = new FakeEventsView();
            var access = new TableAccess(_catalog, _profile, _wallet, _connection, _texts);
            new EventsPresenter(_view, _catalog, _looks, access, _navigation, _search, _time, _texts, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _search.Dispose();
            _catalog.Dispose();
            _navigation.Dispose();
        }

        [Test]
        public void EveryEvent_HasABlockWithItsOwnTerms()
        {
            _api.Answer(
                Tables,
                new CatalogEvent(Id: 12, EventTheme.HappyHour, FreeTable, UsualPrize: 5000, TurnSeconds: 30, RemainingSeconds: 2520),
                new CatalogEvent(Id: 9, EventTheme.Blitz, PaidTable, UsualPrize: null, TurnSeconds: 15, RemainingSeconds: 5 * Hour));

            Assert.That(_view.EventCount, Is.EqualTo(2));
            var happyHour = _looks.Get(EventTheme.HappyHour);
            Assert.That(_view.Events[0], Is.EqualTo((happyHour.Picture, Text(happyHour.Name), Text(TextId.UsualPrize, "5\u00A0000"), 10L)));
            Assert.That(_view.Offers[0], Is.EqualTo(PlayOffer.Available(Text(TextId.FreeEntry))));
            var blitz = _looks.Get(EventTheme.Blitz);
            Assert.That(_view.Events[1], Is.EqualTo((blitz.Picture, Text(blitz.Name), Text(TextId.TurnSeconds, 15), 2800L)));
            Assert.That(_view.Offers[1], Is.EqualTo(PlayOffer.Available(Text(TextId.EntryGold, "1\u00A0500"))));
        }

        [Test]
        public void AThemeTheClientDoesNotKnow_LooksLikeASpecialEvent()
        {
            var unknown = (EventTheme)Enum.GetValues(typeof(EventTheme)).Length;

            _api.Answer(Tables, Event(FreeTable, theme: unknown));

            var special = _looks.Get(EventTheme.Special);
            Assert.That(_view.Events[0].Picture, Is.SameAs(special.Picture));
            Assert.That(_view.Events[0].Title, Is.EqualTo(Text(special.Name)));
        }

        [Test]
        public void ABlockThatCannotBePlayed_NamesTheConnectionThenTheRatingThenTheGold()
        {
            _wallet.Value.Value = 1499;
            _api.Answer(Tables, Event(RatedTable));

            _connection.Value.Value = ConnectionStatus.Retrying;
            Assert.That(_view.Offers[0], Is.EqualTo(PlayOffer.Unavailable(Text(TextId.NoConnectionRetrying))));

            _connection.Value.Value = ConnectionStatus.Connected;
            Assert.That(
                _view.Offers[0],
                Is.EqualTo(PlayOffer.Unavailable(Text(TextId.OpensAtRating, "1\u00A0200"), Text(TextId.RatingToGo, "60", "1\u00A0500"))));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1200);
            Assert.That(
                _view.Offers[0],
                Is.EqualTo(PlayOffer.Unavailable(Text(TextId.NotEnoughGold), Text(TextId.WinMoreGold, "1\u00A0500"))));

            _wallet.Value.Value = 1500;
            Assert.That(_view.Offers[0], Is.EqualTo(PlayOffer.Available(Text(TextId.EntryGold, "1\u00A0500"))));
        }

        [Test]
        public void AnEvent_CanBePlayedWhileNoOtherTableIsOpen()
        {
            _api.Answer(Array.Empty<CatalogTable>(), Event(PaidTable));

            Assert.That(_view.Offers[0], Is.EqualTo(PlayOffer.Available(Text(TextId.EntryGold, "1\u00A0500"))));
        }

        [Test]
        public void Play_JoinsTheTableOfItsEvent()
        {
            _api.Answer(Tables, Event(FreeTable), Event(PaidTable));

            _view.Play.OnNext(1);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(PaidTable.Id)) }));
        }

        [TestCase(Day + 8 * Hour + 3599, TextId.DaysLeft, 1, 8)]
        [TestCase(Day, TextId.DaysLeft, 1, 0)]
        [TestCase(Day - 1, TextId.HoursLeft, 23, 59)]
        [TestCase(5 * Hour + 12 * 60, TextId.HoursLeft, 5, 12)]
        [TestCase(Hour, TextId.HoursLeft, 1, 0)]
        [TestCase(Hour - 1, TextId.TimeLeft, "59:59")]
        [TestCase(42 * 60 + 7, TextId.TimeLeft, "42:07")]
        [TestCase(9, TextId.TimeLeft, "0:09")]
        public void TheTimeLeft_IsShownInItsTwoLargestUnits(int seconds, TextId expected, params object[] amounts)
        {
            _api.Answer(Tables, Event(FreeTable, seconds));

            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(expected, amounts)));
        }

        [Test]
        public void TheCountdown_RunsOnlyWhileTheTabIsOpen()
        {
            _api.Answer(Tables, Event(FreeTable, 100));
            _time.Advance(TimeSpan.FromSeconds(5.4));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:40")));

            _navigation.Open(MainMenuTab.Events);
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:35")));
            _time.Advance(TimeSpan.FromSeconds(0.6));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:34")));
            _time.Advance(TimeSpan.FromSeconds(1));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:33")));

            _navigation.Open(MainMenuTab.Home);
            _time.Advance(TimeSpan.FromSeconds(10));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:33")));

            _navigation.Open(MainMenuTab.Events);
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:23")));
        }

        [Test]
        public void ALabel_IsTouchedOnlyWhenItsTextChanges()
        {
            _navigation.Open(MainMenuTab.Events);
            _api.Answer(Tables, Event(FreeTable, 2 * Hour));
            var changes = _view.LabelChanges;

            _time.Advance(TimeSpan.FromSeconds(1));
            Assert.That(_view.LabelChanges, Is.EqualTo(changes + 1), "1h 59m");
            _time.Advance(TimeSpan.FromSeconds(59));

            Assert.That(_view.LabelChanges, Is.EqualTo(changes + 1));
        }

        [Test]
        public void AnEventThatEnds_StaysAtZeroUntilTheCatalogAnswers()
        {
            _navigation.Open(MainMenuTab.Events);
            _api.Answer(Tables, Event(FreeTable, 2), Event(PaidTable, 100));

            _time.Advance(TimeSpan.FromSeconds(4));

            Assert.That(_view.EventCount, Is.EqualTo(2));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "0:00")));
            Assert.That(_view.TimesLeft[1], Is.EqualTo(Text(TextId.TimeLeft, "1:36")));

            _api.Answer(Tables, Event(PaidTable, 96));

            Assert.That(_view.EventCount, Is.EqualTo(1));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:36")));
            Assert.That(_view.Offers[0], Is.EqualTo(PlayOffer.Available(Text(TextId.EntryGold, "1\u00A0500"))));
        }

        [Test]
        public void OpeningTheTab_LoadsTheTablesAgain()
        {
            _api.Answer(Tables);
            Assert.That(_api.Requests, Is.EqualTo(1));

            _navigation.Open(MainMenuTab.Shop);
            Assert.That(_api.Requests, Is.EqualTo(1));
            _navigation.Open(MainMenuTab.Events);
            Assert.That(_api.Requests, Is.EqualTo(2));

            _api.Answer(Tables, Event(PaidTable));

            Assert.That(_view.EventCount, Is.EqualTo(1));
        }

        [Test]
        public void WithoutEvents_TheTabSaysWhy()
        {
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.LoadingTables)));

            _api.Fail();
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.NoTablesRetrying)));

            _time.Advance(TestRetries.FirstPause);
            _api.Answer(Tables);
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.NoEvents)));

            _connection.Value.Value = ConnectionStatus.SignedInElsewhere;
            Assert.That(_view.Message, Is.EqualTo(Text(TextId.SignedInElsewhere)));
        }

        [Test]
        public void FollowsALanguageSwitch()
        {
            _api.Answer(Tables, Event(FreeTable, 2 * Day, EventTheme.Weekend));

            _texts.SelectNext();

            Assert.That(_view.Events[0].Title, Is.EqualTo(In(NextLanguage, _looks.Get(EventTheme.Weekend).Name)));
            Assert.That(_view.TimesLeft[0], Is.EqualTo(In(NextLanguage, TextId.DaysLeft, 2, 0)));
        }

        [Test]
        public void StopsListeningWhenTheScopeEnds()
        {
            _navigation.Open(MainMenuTab.Events);
            _api.Answer(Tables, Event(FreeTable, 100));

            _lifetime.Dispose();
            _connection.Value.Value = ConnectionStatus.Retrying;
            _time.Advance(TimeSpan.FromSeconds(3));
            _view.Play.OnNext(0);

            Assert.That(_view.Offers[0].IsAvailable, Is.True);
            Assert.That(_view.TimesLeft[0], Is.EqualTo(Text(TextId.TimeLeft, "1:40")));
            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Idle));
        }

        private static CatalogEvent Event(CatalogTable table, int remainingSeconds = Hour, EventTheme theme = EventTheme.Special) =>
            new(Id: table.Id * 100, theme, table, UsualPrize: null, TurnSeconds: 30, remainingSeconds);
    }
}
