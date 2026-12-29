using System;
using System.Collections.Generic;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.FakeTexts;

namespace Durak.Client.Tests.EditMode
{
    public sealed class HomePresenterTests
    {
        private const int Free = 0;
        private const int Cheap = 1;
        private const int Rated = 2;

        private static readonly TableCatalog Catalog = new(
            new TableOffer(entry: 0, prize: 10),
            new TableOffer(entry: 200, prize: 350),
            new TableOffer(entry: 1500, prize: 2800, openingRating: 1200));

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
        private OpponentSearch _search;
        private FakeTexts _texts;
        private FakeHomeView _view;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", 1140));
            _wallet = new FakeWalletModel(2000);
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _search = new OpponentSearch(new FakeRealtimeClient(), _connection, new FakeSceneNavigation(), new FakeTimeProvider(), _lifetime);
            _texts = new FakeTexts();
            _view = new FakeHomeView();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _search.Dispose();
        }

        [TestCase(1200, 1500, Rated)]
        [TestCase(1199, 1500, Cheap)]
        [TestCase(1200, 1499, Cheap)]
        [TestCase(1200, 199, Free)]
        public void OpensAtTheDearestTableWithinReach(int rating, int coins, int expected)
        {
            _profile.Value.Value = new PlayerProfile("Alice", rating);
            _wallet.Value.Value = coins;

            Initialize();

            Assert.That(_view.OpenedAt, Is.EqualTo(expected));
        }

        [Test]
        public void ShowsEveryPrizeAndLocksATableUntilTheRatingOpensIt()
        {
            Initialize();
            Assert.That(_view.Tables[Free], Is.EqualTo((10, false)));
            Assert.That(_view.Tables[Cheap], Is.EqualTo((350, false)));
            Assert.That(_view.Tables[Rated], Is.EqualTo((2800, true)));

            _profile.Value.Value = new PlayerProfile("Alice", 1200);

            Assert.That(_view.Tables[Rated], Is.EqualTo((2800, false)));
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
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.OpensAtRating, "1 200")));
            Assert.That(_view.Detail, Is.EqualTo(Text(TextId.RatingToGo, "60", "1 500")));

            _profile.Value.Value = new PlayerProfile("Alice", 1200);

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
            _connection.Value.Value = ConnectionStatus.Retrying;
            _wallet.Value.Value = 1499;
            Initialize();
            _view.Requests.OnNext(Rated);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NoConnectionRetrying)));

            _connection.Value.Value = ConnectionStatus.Connected;
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.OpensAtRating, "1 200")));

            _profile.Value.Value = new PlayerProfile("Alice", 1200);
            Assert.That(_view.Reason, Is.EqualTo(Text(TextId.NotEnoughGold)));

            _wallet.Value.Value = 1500;
            Assert.That(_view.Available, Is.True);
        }

        [Test]
        public void PlayLooksForAnOpponent()
        {
            Initialize();

            _view.Play.OnNext(Unit.Default);

            Assert.That(_search.Stage.CurrentValue, Is.EqualTo(SearchStage.Looking));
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
            Assert.That(_search.Stage.CurrentValue, Is.Not.EqualTo(SearchStage.Looking));
        }

        private void Initialize() =>
            new HomePresenter(_view, Catalog, _profile, _wallet, _connection, _search, _texts, _lifetime).Initialize();
    }
}
