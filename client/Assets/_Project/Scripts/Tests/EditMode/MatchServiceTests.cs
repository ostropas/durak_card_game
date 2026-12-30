using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchServiceTests
    {
        private const int Table = 5;

        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");
        private static readonly Guid Match = new("0a1b2c3d-0000-0000-0000-000000000002");
        private static readonly Guid OtherMatch = new("0a1b2c3d-0000-0000-0000-000000000003");

        private FakeRealtimeClient _client;
        private FakeConnectionStatus _connection;
        private FakeSceneNavigation _navigation;
        private RecordingLogHandler _log;
        private FakeTimeProvider _time;
        private ScopeLifetime _lifetime;
        private MatchService _service;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _navigation = new FakeSceneNavigation();
            _log = new RecordingLogHandler();
            _time = new FakeTimeProvider();
            _lifetime = new ScopeLifetime();
            _service = new MatchService(_client, _connection, _navigation, new Logger(_log), _time, _lifetime);
            _service.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _service.Dispose();
        }

        [Test]
        public void Start_AsksForAMatchAndShowsItsSnapshot()
        {
            Assert.That(_client.Sent, Is.EqualTo(new[] { ReturnToMatch }));
            Assert.That(State, Is.Null);

            Found(Match);
            Snapshot(3, SixOfClubs);

            Assert.That(State.Version, Is.EqualTo(3));
            Assert.That(State.View.Hand, Is.EqualTo(new[] { SixOfClubs }));
            Assert.That(State.AvailableActions, Is.EqualTo(new[] { Attack(SixOfClubs) }));
        }

        [Test]
        public void FoundMatch_IsAnsweredFromTheTable()
        {
            Assert.That(_service.IsMatchFound.CurrentValue, Is.False);
            _client.Sent.Clear();

            Found(Match);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.TableReady, new TableReady(Match)) }));
            Assert.That(_service.IsMatchFound.CurrentValue, Is.True);
            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.NotSearching));
            Assert.That(State, Is.Null);
        }

        [Test]
        public void Update_ReplacesTheState()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);

            Update(4, TenOfClubs);

            Assert.That(State.Version, Is.EqualTo(4));
            Assert.That(State.View.Hand, Is.EqualTo(new[] { TenOfClubs }));
            Assert.That(State.AvailableActions, Is.EqualTo(new[] { Attack(TenOfClubs) }));
        }

        [Test]
        public void State_NamesTheOpponentAndTheClockOfTheMatch([Values] bool againstBot)
        {
            Found(Match, againstBot);
            var clock = new SeatClock(0, 12_000, 30_000);

            _client.Receive(MessageType.MatchSnapshot, new MatchSnapshot(3, View(), Array.Empty<MatchAction>(), new[] { clock }));

            Assert.That(State.Clock, Is.EqualTo(clock));
            Assert.That(State.Opponent, Is.EqualTo(Seats(againstBot)[0]));

            clock = new SeatClock(1, 30_000, 30_000);
            _client.Receive(
                MessageType.MatchUpdate,
                new MatchUpdate(4, Array.Empty<MatchEvent>(), View(), Array.Empty<MatchAction>(), new[] { clock }));

            Assert.That(State.Clock, Is.EqualTo(clock));
            Assert.That(State.Opponent, Is.EqualTo(Seats(againstBot)[0]));
        }

        [Test]
        public void LeavingBeforeTheDeal_IsToldToTheServerAtOnce([Values] bool matchFound)
        {
            if (matchFound)
            {
                Found(Match);
            }

            _client.Sent.Clear();

            _service.LeaveBeforeTheDeal();

            Assert.That(_client.Sent.Select(sent => sent.Type), Is.EqualTo(new[] { MessageType.QueueLeave }));
        }

        [Test]
        public void ClosingTheTable_SendsNothing_SoTheSeatWaitsForAReturn([Values] bool dealt)
        {
            Found(Match);
            if (dealt)
            {
                Snapshot(3, SixOfClubs);
            }

            _client.Sent.Clear();

            _service.Dispose();

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void LeaveBeforeTheDeal_OfADealtMatch_SendsNothing()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            _client.Sent.Clear();

            _service.LeaveBeforeTheDeal();

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void Concede_GivesUpTheMatchInPlay()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            _client.Sent.Clear();

            _service.Concede();

            Assert.That(_client.Sent, Is.EqualTo(new[] { (MessageType.Concede, (object)new Concede(Match)) }));
        }

        [Test]
        public void Concede_WithoutAMatchInPlay_SendsNothing([Values] bool finished)
        {
            Found(Match);
            if (finished)
            {
                Finish(8);
            }

            _client.Sent.Clear();

            _service.Concede();

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void LeavingTheTable_AfterTheEnd_SendsNothing()
        {
            Found(Match);
            Finish(8);
            _client.Sent.Clear();

            _service.Dispose();

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void OpponentStatus_FollowsTheServerAndKeepsTheState()
        {
            Found(Match, againstBot: false);
            Snapshot(3, SixOfClubs, SeatStatus.Disconnected, SeatStatus.Connected);
            var state = State;
            Assert.That(_service.OpponentStatus.CurrentValue, Is.EqualTo(SeatStatus.Disconnected));

            _client.Receive(MessageType.SeatStatusChanged, new SeatStatusChanged(0, SeatStatus.PlayedByBot));

            Assert.That(_service.OpponentStatus.CurrentValue, Is.EqualTo(SeatStatus.PlayedByBot));
            Assert.That(State, Is.SameAs(state), "a new state restarts the turn timer and drops the selected card");

            Snapshot(4, SixOfClubs);
            Assert.That(_service.OpponentStatus.CurrentValue, Is.EqualTo(SeatStatus.Connected), "an older server names no statuses");
        }

        [Test]
        public void EveryAction_IsSentWithTheVersionThePlayerSaw()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            Update(9, SixOfClubs);
            _client.Sent.Clear();

            _service.Play(Attack(SixOfClubs));
            _service.Play(Defend(TenOfClubs, SixOfClubs));
            _service.Play(Transfer(EightOfHearts));
            _service.Play(Take());
            _service.Play(Done());
            _service.Play(TakeBack(25));

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[]
            {
                (MessageType.Attack, new Attack(9, SixOfClubs)),
                (MessageType.Defend, new Defend(9, SixOfClubs, TenOfClubs)),
                (MessageType.Transfer, new Transfer(9, EightOfHearts)),
                (MessageType.Take, new Take(9)),
                (MessageType.Done, new Done(9)),
                (MessageType.TakeBack, new TakeBack(9))
            }));
        }

        [Test]
        public void StaleCardPlay_IsSentOnceMoreAtTheNewVersion([Values] bool defending)
        {
            var play = defending ? Defend(TenOfClubs, SixOfClubs) : Attack(SixOfClubs);
            Found(Match);
            Update(3, new[] { play });
            _service.Play(play);
            _client.Sent.Clear();

            Update(4, new[] { play, Attack(TenOfClubs) });
            Reply(_client.LastRequestId, CommandOutcome.Stale);
            Update(5, new[] { play });
            Reply(_client.LastRequestId, CommandOutcome.Stale);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[]
            {
                defending
                    ? (MessageType.Defend, new Defend(4, SixOfClubs, TenOfClubs))
                    : (MessageType.Attack, new Attack(4, SixOfClubs))
            }));
        }

        [Test]
        public void StaleCardPlay_IsDroppedOnceTheServerNoLongerOffersIt()
        {
            Found(Match);
            Update(3, SixOfClubs);
            _service.Play(Attack(SixOfClubs));
            _client.Sent.Clear();

            Update(4, TenOfClubs);
            Reply(_client.LastRequestId, CommandOutcome.Stale);

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void StaleThrowIn_IsDroppedOnceTheOpponentTransferredTheAttack()
        {
            Found(Match);
            Update(3, new[] { Attack(EightOfClubs) });
            _service.Play(Attack(EightOfClubs));
            _client.Sent.Clear();

            Update(4, new[] { Transfer(EightOfClubs), Take() }, Transferred(0, EightOfHearts));
            Reply(_client.LastRequestId, CommandOutcome.Stale);

            Assert.That(_client.Sent, Is.Empty);
        }

        [TestCase(MatchEventKind.TrickBeaten)]
        [TestCase(MatchEventKind.CardsTaken)]
        public void StaleCardPlay_IsNotCarriedIntoTheNextBout(MatchEventKind endOfBout)
        {
            Found(Match);
            Update(3, SixOfClubs);
            _service.Play(Attack(SixOfClubs));
            _client.Sent.Clear();

            Update(4, new[] { Attack(SixOfClubs) }, new MatchEvent(endOfBout, null, null, null, 2));
            Reply(_client.LastRequestId, CommandOutcome.Stale);

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void StaleCommandWithoutACard_IsLeftToThePlayer(
            [Values(MatchActionKind.Take, MatchActionKind.Done, MatchActionKind.TakeBack)] MatchActionKind kind)
        {
            var action = new MatchAction(kind, null, null);
            Found(Match);
            Update(3, new[] { action });
            _service.Play(action);
            _client.Sent.Clear();

            Update(4, new[] { action });
            Reply(_client.LastRequestId, CommandOutcome.Stale);

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void StaleReply_ResendsTheCardItAnswers()
        {
            var plays = new[] { Attack(SixOfClubs), Attack(TenOfClubs), Attack(EightOfHearts) };
            Found(Match);
            Update(3, plays);
            _service.Play(plays[0]);
            var accepted = _client.LastRequestId;
            _service.Play(plays[1]);
            var stale = _client.LastRequestId;
            _service.Play(plays[2]);
            _client.Sent.Clear();

            Update(4, plays);
            Reply(stale, CommandOutcome.Stale);
            Reply(accepted, CommandOutcome.Accepted);

            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.Attack, new Attack(4, TenOfClubs)) }));
        }

        [Test]
        public void StaleReply_AfterAReconnect_ResendsNothing()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            _service.Play(Attack(SixOfClubs));
            var stale = _client.LastRequestId;
            Welcome(Match);
            Found(Match);
            Snapshot(4, SixOfClubs);
            _client.Sent.Clear();

            Reply(stale, CommandOutcome.Stale);

            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void AcceptedCard_IsBeingPlayedUntilItLeavesTheHand()
        {
            Found(Match);
            Update(3, new[] { Attack(SixOfClubs), Attack(TenOfClubs) });
            Assert.That(CardsBeingPlayed, Is.Empty);

            _service.Play(Attack(SixOfClubs));
            Assert.That(CardsBeingPlayed, Is.EqualTo(new[] { SixOfClubs }));
            Reply(_client.LastRequestId, CommandOutcome.Accepted);
            Assert.That(CardsBeingPlayed, Is.EqualTo(new[] { SixOfClubs }), "the reply arrives before the update");
            Update(4, new[] { Attack(TenOfClubs) });

            Assert.That(CardsBeingPlayed, Is.Empty);
        }

        [Test]
        public void CardSentAgain_IsBeingPlayedUntilItIsStaleASecondTime()
        {
            var plays = new[] { Attack(SixOfClubs), Attack(TenOfClubs) };
            Found(Match);
            Update(3, plays);
            _service.Play(plays[0]);

            Update(4, plays);
            Assert.That(CardsBeingPlayed, Is.EqualTo(new[] { SixOfClubs }), "the opponent moved first");
            Reply(_client.LastRequestId, CommandOutcome.Stale);
            Assert.That(CardsBeingPlayed, Is.EqualTo(new[] { SixOfClubs }), "sent again");
            Update(5, plays);
            Reply(_client.LastRequestId, CommandOutcome.Stale);

            Assert.That(CardsBeingPlayed, Is.Empty);
        }

        [Test]
        public void RefusedCard_IsNoLongerBeingPlayed_WhileTheOtherOneIs([Values] bool stale)
        {
            Found(Match);
            Update(3, new[] { Attack(SixOfClubs), Attack(TenOfClubs) });
            _service.Play(Attack(SixOfClubs));
            var refused = _client.LastRequestId;
            _service.Play(Attack(TenOfClubs));
            Assert.That(CardsBeingPlayed, Is.EquivalentTo(new[] { SixOfClubs, TenOfClubs }));

            if (stale)
            {
                _client.Receive(
                    MessageType.MatchUpdate,
                    new MatchUpdate(4, Array.Empty<MatchEvent>(), View(new[] { SixOfClubs, TenOfClubs }), new[] { Attack(TenOfClubs) }));
            }

            Reply(refused, stale ? CommandOutcome.Stale : CommandOutcome.Rejected);

            Assert.That(CardsBeingPlayed, Is.EqualTo(new[] { TenOfClubs }));
        }

        [TestCase(MatchEventKind.TrickBeaten)]
        [TestCase(MatchEventKind.CardsTaken)]
        public void EndOfBout_LeavesNoCardBeingPlayed(MatchEventKind endOfBout)
        {
            Found(Match);
            Update(3, SixOfClubs);
            _service.Play(Attack(SixOfClubs));

            Update(4, new[] { Attack(SixOfClubs) }, new MatchEvent(endOfBout, null, null, null, 2));

            Assert.That(CardsBeingPlayed, Is.Empty);
        }

        [Test]
        public void CardPlayedIntoALostConnection_IsBeingPlayedUntilTheSnapshot()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            _service.Play(Attack(SixOfClubs));

            Welcome(Match);
            Found(Match);
            Assert.That(CardsBeingPlayed, Is.EqualTo(new[] { SixOfClubs }));
            Snapshot(3, SixOfClubs);

            Assert.That(CardsBeingPlayed, Is.Empty);
        }

        [Test]
        public void Reconnect_ToTheRunningMatch_AsksForItAndKeepsTheTable()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            _client.Sent.Clear();

            Welcome(Match);

            Assert.That(_client.Sent, Is.EqualTo(new[] { ReturnToMatch }));
            Assert.That(State.Version, Is.EqualTo(3));
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void Reconnect_WithoutTheMatch_OpensTheMainMenu([Values] bool anotherMatchRuns)
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            _client.Sent.Clear();

            Welcome(anotherMatchRuns ? OtherMatch : null);

            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void Reconnect_WhileWaitingForAMatch_AsksAgain([Values] bool theMatchHasStarted)
        {
            _client.Sent.Clear();

            Welcome(theMatchHasStarted ? Match : null);

            Assert.That(_client.Sent, Is.EqualTo(new[] { ReturnToMatch }));
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void Reconnect_AfterTheEnd_LeavesTheResultOnTheScreen()
        {
            Found(Match);
            Finish(8);
            _client.Sent.Clear();

            Welcome(null);

            Assert.That(State.IsFinished, Is.True);
            Assert.That(_client.Sent, Is.Empty);
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void PlayAgain_ShowsTheSearch_ThenTheFoundOpponent_ThenTakesTheSeatAndWaitsAtTheTable([Values] bool againstBot)
        {
            Found(Match);
            Finish(8);
            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.NotSearching));

            _service.PlayAgain();
            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.Looking));
            _client.Sent.Clear();

            Found(OtherMatch, againstBot);
            Assert.That(
                _service.NextMatchSearch.CurrentValue,
                Is.EqualTo(againstBot
                    ? new NextMatchSearchState(NextMatchStage.FoundBot)
                    : new NextMatchSearchState(NextMatchStage.FoundPlayer, new PublicProfile("Bob", AvatarId.Captain))));
            _time.Advance(MatchService.OpponentShownFor - TimeSpan.FromMilliseconds(1));
            Assert.That(_client.Sent, Is.Empty);

            _time.Advance(TimeSpan.FromMilliseconds(1));
            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.TableReady, new TableReady(OtherMatch)) }));
            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.NotSearching));
            Assert.That(State, Is.Null);
        }

        [Test]
        public void ReconnectWhileTheFoundOpponentIsShown_ShowsThemAgain_AndTakesTheSeatOnce()
        {
            var half = MatchService.OpponentShownFor / 2;
            Found(Match);
            Finish(8);
            _service.PlayAgain();
            Found(OtherMatch, againstBot: false);
            _time.Advance(half);
            _client.Sent.Clear();

            Welcome(OtherMatch);
            Found(OtherMatch, againstBot: false);
            _time.Advance(half);
            Assert.That(_client.Sent.Select(sent => sent.Type), Is.EqualTo(new[] { MessageType.QueueJoin }));
            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.FoundPlayer));

            _time.Advance(half);
            Assert.That(_client.Sent.Select(sent => sent.Type), Is.EqualTo(new[] { MessageType.QueueJoin, MessageType.TableReady }));
            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.NotSearching));
        }

        [Test]
        public void MatchDealtWhileItsOpponentIsShown_EndsTheSearch_AndTheSeatIsNotAskedForLater()
        {
            Found(Match);
            Finish(8);
            _service.PlayAgain();
            Found(OtherMatch);
            _client.Sent.Clear();

            Snapshot(0, TenOfClubs);
            _time.Advance(MatchService.OpponentShownFor);

            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.NotSearching));
            Assert.That(_client.Sent, Is.Empty);
        }

        [Test]
        public void PlayAgain_ClearsTheTableAndIgnoresTheOldMatch()
        {
            Found(Match, tableId: Table);
            Finish(8);
            _client.Sent.Clear();

            _service.PlayAgain();
            Update(9, SixOfClubs);

            Assert.That(State, Is.Null);
            Assert.That(_service.IsMatchFound.CurrentValue, Is.False);
            Assert.That(_client.Sent, Is.EqualTo(new[] { Join(Table) }));

            Found(OtherMatch);
            Snapshot(0, TenOfClubs);

            Assert.That(State.View.Hand, Is.EqualTo(new[] { TenOfClubs }));
        }

        [Test]
        public void PlayAgain_AsksForTheSameTableUntilTheNextMatchIsFound()
        {
            Found(Match, tableId: Table);
            Finish(8);
            _service.PlayAgain();
            _client.Sent.Clear();

            Welcome(null);
            Assert.That(_client.Sent, Is.EqualTo(new[] { Join(Table) }));
            Found(OtherMatch, tableId: Table);
            _client.Sent.Clear();
            Welcome(OtherMatch);

            Assert.That(_client.Sent, Is.EqualTo(new[] { ReturnToMatch }));
        }

        [TestCase(QueueRefusalReason.TableClosed, NextMatchStage.TableClosed)]
        [TestCase(QueueRefusalReason.RatingTooLow, NextMatchStage.RatingTooLow)]
        [TestCase(QueueRefusalReason.NotEnoughCoins, NextMatchStage.NotEnoughCoins)]
        public void RefusedPlayAgain_EndsTheSearchAndIsNotAskedForAgain(QueueRefusalReason reason, NextMatchStage expected)
        {
            Found(Match, tableId: Table);
            Finish(8);
            _service.PlayAgain();
            var join = _client.LastRequestId;
            _client.Sent.Clear();

            Refuse(reason, join);
            Welcome(null);

            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(expected));
            Assert.That(_client.Sent, Is.Empty);
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void ReturnToAMatchThatNoLongerRuns_OpensTheMainMenu([Values] bool dealt)
        {
            if (dealt)
            {
                Found(Match);
                Snapshot(3, SixOfClubs);
                Welcome(Match);
            }

            Refuse(QueueRefusalReason.NoRunningMatch, _client.LastRequestId);

            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
        }

        [Test]
        public void MatchThatEndsDuringTheReturn_LeavesTheResultOnTheScreen()
        {
            Found(Match);
            Snapshot(3, SixOfClubs);
            Welcome(Match);
            var join = _client.LastRequestId;
            Finish(8);

            Refuse(QueueRefusalReason.NoRunningMatch, join);

            Assert.That(State.IsFinished, Is.True);
            Assert.That(_navigation.Opened, Is.Empty);
        }

        [Test]
        public void RefusalOfAnEarlierJoin_IsIgnored()
        {
            var earlier = _client.LastRequestId;
            Found(Match, tableId: Table);
            Finish(8);
            _service.PlayAgain();

            Refuse(QueueRefusalReason.TableClosed, earlier);

            Assert.That(_service.NextMatchSearch.CurrentValue.Stage, Is.EqualTo(NextMatchStage.Looking));
        }

        [Test]
        public void Reward_IsTheOneOfTheMatchOnTheScreen()
        {
            Found(Match);
            Finish(8);
            Assert.That(_service.Reward.CurrentValue, Is.Null);

            var ended = new MatchEnded(Match, 16, 50);
            _client.Receive(MessageType.MatchEnded, ended);
            Assert.That(_service.Reward.CurrentValue, Is.EqualTo(ended));

            _service.PlayAgain();
            Assert.That(_service.Reward.CurrentValue, Is.Null);
        }

        [Test]
        public void RewardOfTheMatchBefore_IsIgnored([Values] bool nextMatchFound)
        {
            Found(Match);
            Finish(8);
            _service.PlayAgain();
            if (nextMatchFound)
            {
                Found(OtherMatch);
            }

            _client.Receive(MessageType.MatchEnded, new MatchEnded(Match, 16, 50));

            Assert.That(_service.Reward.CurrentValue, Is.Null);
        }

        [TestCase(ConnectionStatus.SignInFailed)]
        [TestCase(ConnectionStatus.UpdateRequired)]
        [TestCase(ConnectionStatus.SignedInElsewhere)]
        public void ConnectionGivenUp_OpensTheMainMenu(ConnectionStatus status)
        {
            _connection.Value.Value = ConnectionStatus.Retrying;
            Assert.That(_navigation.Opened, Is.Empty);

            _connection.Value.Value = status;

            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
        }

        [Test]
        public void RejectedCommand_IsLoggedWithItsReason()
        {
            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Accepted, null));
            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Stale, null));
            Assert.That(_log.Messages, Is.Empty);

            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Rejected, RejectionReason.CardNotInHand));

            Assert.That(_log.Messages, Has.Count.EqualTo(1));
            Assert.That(_log.Messages[0], Does.Contain(nameof(RejectionReason.CardNotInHand)));
        }

        [Test]
        public void RefusedTakeBack_IsToldApartFromOtherReplies()
        {
            var refusals = 0;
            _service.TakeBackRefused.Subscribe(_ => refusals++).AddTo(_lifetime);

            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Accepted, null));
            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Stale, null));
            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Rejected, RejectionReason.CardNotInHand));
            Assert.That(refusals, Is.Zero);

            _client.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Rejected, RejectionReason.TakeBackUnavailable));
            Assert.That(refusals, Is.EqualTo(1));
        }

        private MatchState State => _service.State.CurrentValue;
        private static (MessageType, object) ReturnToMatch => (MessageType.QueueJoin, new QueueJoin());
        private IReadOnlyList<Card> CardsBeingPlayed => _service.CardsBeingPlayed.CurrentValue;

        private static (MessageType, object) Join(int table) => (MessageType.QueueJoin, new QueueJoin(table));

        private void Welcome(Guid? activeMatch) => _client.Receive(MessageType.Welcome, new Welcome(Player, activeMatch));

        private void Found(Guid match, bool againstBot = true, int? tableId = null) =>
            _client.Receive(MessageType.MatchFound, new MatchFound(match, Seats(againstBot), tableId, Seat: 1));

        private void Refuse(QueueRefusalReason reason, uint requestId) =>
            _client.Receive(MessageType.QueueRefused, new QueueRefused(reason), requestId);

        private void Snapshot(int version, Card card, params SeatStatus[] statuses) =>
            _client.Receive(MessageType.MatchSnapshot, new MatchSnapshot(version, View(new[] { card }), new[] { Attack(card) }, null, statuses.Length == 0 ? null : statuses));

        private void Update(int version, Card card) =>
            _client.Receive(MessageType.MatchUpdate, new MatchUpdate(version, Array.Empty<MatchEvent>(), View(new[] { card }), new[] { Attack(card) }));

        private void Update(int version, MatchAction[] actions, params MatchEvent[] events) =>
            _client.Receive(MessageType.MatchUpdate, new MatchUpdate(version, events, View(CardsOf(actions)), actions));

        private static Card[] CardsOf(IEnumerable<MatchAction> actions) =>
            actions.Where(action => action.Card != null).Select(action => action.Card).ToArray();

        private void Reply(uint requestId, CommandOutcome outcome) =>
            _client.Receive(MessageType.CommandReply, new CommandReply(outcome, null), requestId);

        private void Finish(int version) =>
            _client.Receive(
                MessageType.MatchUpdate,
                new MatchUpdate(version, Array.Empty<MatchEvent>(), View(phase: MatchPhase.Finished, loser: 0), Array.Empty<MatchAction>()));
    }
}
