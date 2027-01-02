using System;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.FakeTexts;

namespace Durak.Client.Tests.EditMode
{
    public sealed class OpponentSearchTests
    {
        private const int Table = 5;

        private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);
        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");
        private static readonly Guid Match = new("0a1b2c3d-0000-0000-0000-000000000002");

        private FakeRealtimeClient _client;
        private FakeConnectionStatus _connection;
        private FakeSceneNavigation _scenes;
        private FakeTimeProvider _time;
        private FakeSearchView _view;
        private FakeProfileModel _profile;
        private ScopeLifetime _lifetime;
        private OpponentSearch _search;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _scenes = new FakeSceneNavigation();
            _time = new FakeTimeProvider();
            _view = new FakeSearchView();
            _lifetime = new ScopeLifetime();
            _search = new OpponentSearch(_client, _connection, _scenes, _time, _lifetime);
            _search.Initialize();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1200));
            new SearchPresenter(_view, _search, _profile, new FakeTexts(), _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _search.Dispose();
        }

        [Test]
        public void Search_AsksForAMatchOnce()
        {
            Assert.That(_view.Shown, Is.EqualTo(new[] { "hidden" }));
            Assert.That(_client.Sent, Is.Empty);

            _search.Start(Table);
            _search.Start(Table);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(Table)) }));
            Assert.That(_view.Shown.Last(), Is.EqualTo("looking"));
        }

        [Test]
        public void SearchForTheTutorial_HasNoCancel()
        {
            _search.StartTutorial(Table);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(Table, WantsTutorial: true)) }));
            Assert.That(_view.Shown.Last(), Is.EqualTo("looking without a cancel"));
        }

        [Test]
        public void SearchForTheTutorial_EndsWithItsConnection()
        {
            _search.StartTutorial(Table);

            _connection.Value.Value = ConnectionStatus.Retrying;

            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Idle));
            Assert.That(_view.Shown.Last(), Is.EqualTo("hidden"));
            _client.Sent.Clear();
            _connection.Value.Value = ConnectionStatus.Connected;
            _client.Receive(MessageType.Welcome, new Welcome(Player, Match, IsNewcomer: true, IsTutorialActive: true));
            Assert.That(_client.Sent, Is.Empty, "The player starts it again from the invitation");
            Assert.That(_scenes.Opened, Is.Empty);
        }

        [Test]
        public void Player_IsShownWithTheirOwnAvatar()
        {
            Assert.That(_view.Player, Is.EqualTo(AvatarId.Dancer));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Countess, 1200);

            Assert.That(_view.Player, Is.EqualTo(AvatarId.Countess));
        }

        [Test]
        public void FoundOpponent_IsShownBeforeTheTableOpens([Values] bool againstBot, [Values(0, 1)] int seat)
        {
            _search.Start(Table);

            Found(againstBot, seat);

            Assert.That(_view.Shown.Last(), Is.EqualTo(againstBot ? Text(TextId.Bot) : "Bob"));
            Assert.That(_view.Opponent, Is.EqualTo(againstBot ? null : AvatarId.Captain));
            _time.Advance(OpponentSearch.OpponentShownFor - Moment);
            Assert.That(_scenes.Opened, Is.Empty);
            _time.Advance(Moment);
            Assert.That(_scenes.Opened, Is.EqualTo(new[] { "Gameplay" }));
        }

        [Test]
        public void MatchThatIsAlreadyRunning_OpensTheTableAtOnce()
        {
            _search.Start(Table);
            Found(againstBot: true);

            _client.Receive(MessageType.MatchSnapshot, new MatchSnapshot(3, Matches.View(), Array.Empty<MatchAction>()));

            Assert.That(_scenes.Opened, Is.EqualTo(new[] { "Gameplay" }));
            _time.Advance(OpponentSearch.OpponentShownFor);
            Assert.That(_scenes.Opened, Is.EqualTo(new[] { "Gameplay" }), "The table is opened once");
            Assert.That(_view.Shown.Last(), Is.EqualTo(Text(TextId.Bot)), "The panel stays under the darkening screen");
        }

        [Test]
        public void Cancel_LeavesTheQueueAndHidesThePanel()
        {
            _search.Start(Table);
            _client.Sent.Clear();

            _view.Cancel.OnNext(Unit.Default);

            Assert.That(SentTypes(), Is.EqualTo(new[] { MessageType.QueueLeave }));
            Assert.That(_view.Shown.Last(), Is.EqualTo("hidden"));

            Found(againstBot: false);
            _time.Advance(OpponentSearch.OpponentShownFor);
            Assert.That(_scenes.Opened, Is.Empty, "A match found after the cancel belongs to nobody here");
        }

        [Test]
        public void Cancel_AfterTheOpponentIsFound_KeepsTheSeat()
        {
            _search.Start(Table);
            Found(againstBot: false);
            _client.Sent.Clear();

            _view.Cancel.OnNext(Unit.Default);
            _time.Advance(OpponentSearch.OpponentShownFor);

            Assert.That(_client.Sent, Is.Empty);
            Assert.That(_scenes.Opened, Is.EqualTo(new[] { "Gameplay" }));
        }

        [Test]
        public void Reconnect_WhileLooking_AsksAgain()
        {
            _search.Start(Table);
            _client.Sent.Clear();

            _client.Receive(MessageType.Welcome, new Welcome(Player, null));

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(Table)) }));
            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Looking));
        }

        [TestCase(QueueRefusalReason.TableClosed, TextId.TableClosed)]
        [TestCase(QueueRefusalReason.RatingTooLow, TextId.RatingTooLow)]
        [TestCase(QueueRefusalReason.NotEnoughCoins, TextId.NotEnoughGold)]
        public void Refusal_EndsTheSearchAndSaysWhyUntilItIsClosed(QueueRefusalReason reason, TextId expected)
        {
            _search.Start(Table);

            Refuse(reason, _client.LastRequestId);

            Assert.That(_view.Shown.Last(), Is.EqualTo($"{Text(expected)} [{Text(TextId.Close)}]"));
            _client.Sent.Clear();
            _client.Receive(MessageType.Welcome, new Welcome(Player, null));
            _view.Cancel.OnNext(Unit.Default);
            Assert.That(_client.Sent, Is.Empty, "The search is over");
            Assert.That(_view.Shown.Last(), Is.EqualTo("hidden"));

            _search.Start(Table + 1);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(Table + 1)) }));
        }

        [Test]
        public void RefusalOfARequestOfTheTableBefore_DoesNotEndTheSearch()
        {
            var requestOfTheTable = _client.NextRequestId();
            _search.Start(Table);

            Refuse(QueueRefusalReason.NoRunningMatch, requestOfTheTable);

            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Looking));
        }

        [Test]
        public void RefusalOfACancelledSearch_DoesNotEndTheNextOne()
        {
            _search.Start(Table);
            var cancelled = _client.LastRequestId;
            _view.Cancel.OnNext(Unit.Default);
            _search.Start(Table + 1);

            Refuse(QueueRefusalReason.RatingTooLow, cancelled);

            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Looking));
        }

        [Test]
        public void Reconnect_ToAMatchFoundWhileOffline_OpensTheTable()
        {
            _search.Start(Table);
            _client.Sent.Clear();

            _client.Receive(MessageType.Welcome, new Welcome(Player, Match));

            Assert.That(_scenes.Opened, Is.EqualTo(new[] { "Gameplay" }));
            Assert.That(_view.Shown.Last(), Is.EqualTo("looking"), "The panel stays under the darkening screen");
            _search.Dispose();
            Assert.That(_client.Sent, Is.Empty, "The seat at the found match is kept");
        }

        [Test]
        public void Reconnect_ToAnUnfinishedTutorial_AsksForTheTableInsteadOfOpeningIt()
        {
            _search.Start(Table);
            _client.Sent.Clear();

            _client.Receive(MessageType.Welcome, new Welcome(Player, Match, IsNewcomer: true, IsTutorialActive: true));

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(Table)) }));
            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Looking));
            Assert.That(_scenes.Opened, Is.Empty);
        }

        [Test]
        public void Welcome_WithoutASearch_IsNotAnswered()
        {
            _client.Receive(MessageType.Welcome, new Welcome(Player, null));

            Assert.That(_client.Sent, Is.Empty);
            Assert.That(_scenes.Opened, Is.Empty);
        }

        [TestCase(ConnectionStatus.SignInFailed)]
        [TestCase(ConnectionStatus.UpdateRequired)]
        [TestCase(ConnectionStatus.SignedInElsewhere)]
        public void ConnectionThatWillNotComeBack_StopsTheSearch(ConnectionStatus status)
        {
            _search.Start(Table);

            _connection.Value.Value = status;

            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Idle));
            Assert.That(_view.Shown.Last(), Is.EqualTo("hidden"));
        }

        [Test]
        public void LostConnection_KeepsLooking()
        {
            _search.Start(Table);

            _connection.Value.Value = ConnectionStatus.Retrying;

            Assert.That(_search.State.CurrentValue.Stage, Is.EqualTo(SearchStage.Looking));
        }

        [Test]
        public void ClosingTheMenu_LeavesTheQueueOnlyWhileLooking([Values] bool found)
        {
            _search.Start(Table);
            if (found)
            {
                Found(againstBot: false);
            }

            _client.Sent.Clear();

            _search.Dispose();

            Assert.That(SentTypes(), Is.EqualTo(found ? Array.Empty<MessageType>() : new[] { MessageType.QueueLeave }));
        }

        private MessageType[] SentTypes() => _client.Sent.Select(sent => sent.Type).ToArray();

        private void Refuse(QueueRefusalReason reason, uint requestId) =>
            _client.Receive(MessageType.QueueRefused, new QueueRefused(reason), requestId);

        private void Found(bool againstBot, int seat = 1) =>
            _client.Receive(MessageType.MatchFound, new MatchFound(Match, Matches.Seats(againstBot, seat), Seat: seat));
    }
}
