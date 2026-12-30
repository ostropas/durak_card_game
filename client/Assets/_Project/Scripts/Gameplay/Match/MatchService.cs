using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchService : IMatchModel, IMatchService, IInitializable, IDisposable
    {
        public static readonly TimeSpan OpponentShownFor = TimeSpan.FromSeconds(1.2);

        private readonly ReactiveProperty<MatchState> _state = new();
        private readonly ReactiveProperty<IReadOnlyList<Card>> _cardsBeingPlayed = new(Array.Empty<Card>());
        private readonly ReactiveProperty<SeatStatus> _opponentStatus = new();
        private readonly ReactiveProperty<bool> _isMatchFound = new();
        private readonly ReactiveProperty<NextMatchSearchState> _nextMatchSearch = new(new NextMatchSearchState(NextMatchStage.NotSearching));
        private readonly ReactiveProperty<MatchEnded> _reward = new();
        private readonly Subject<Unit> _takeBackRefused = new();
        private readonly SerialDisposable _takingTheSeat = new();
        private readonly IRealtimeClient _client;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly ILogger _logger;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private readonly Dictionary<uint, (MatchAction Action, bool IsRepeat)> _cardPlays = new();
        private MatchFound _match;
        private int? _searchedTable;
        private uint _lastJoin;

        public MatchService(
            IRealtimeClient client,
            IConnectionStatusModel connection,
            ISceneNavigation navigation,
            ILogger logger,
            TimeProvider time,
            IScopeLifetime lifetime)
        {
            _client = client;
            _connection = connection;
            _navigation = navigation;
            _logger = logger;
            _time = time;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<MatchState> State => _state;
        public ReadOnlyReactiveProperty<IReadOnlyList<Card>> CardsBeingPlayed => _cardsBeingPlayed;
        public ReadOnlyReactiveProperty<SeatStatus> OpponentStatus => _opponentStatus;
        public ReadOnlyReactiveProperty<bool> IsMatchFound => _isMatchFound;
        public ReadOnlyReactiveProperty<NextMatchSearchState> NextMatchSearch => _nextMatchSearch;
        public ReadOnlyReactiveProperty<MatchEnded> Reward => _reward;
        public Observable<Unit> TakeBackRefused => _takeBackRefused;

        private bool IsSearchRefused =>
            _nextMatchSearch.Value.Stage is NextMatchStage.TableClosed or NextMatchStage.RatingTooLow or NextMatchStage.NotEnoughCoins;

        public void Initialize()
        {
            _client.Received
                .Subscribe(this, static (envelope, match) => match.Handle(envelope))
                .AddTo(_lifetime);

            _connection.Status
                .Where(static status => status is ConnectionStatus.SignInFailed or ConnectionStatus.UpdateRequired or ConnectionStatus.SignedInElsewhere)
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenMainMenu())
                .AddTo(_lifetime);

            AskForMatch();
        }

        public void Dispose()
        {
            _state.Dispose();
            _cardsBeingPlayed.Dispose();
            _opponentStatus.Dispose();
            _isMatchFound.Dispose();
            _takingTheSeat.Dispose();
            _nextMatchSearch.Dispose();
            _reward.Dispose();
            _takeBackRefused.Dispose();
        }

        public void PlayAgain()
        {
            _searchedTable = _match.TableId;
            _match = null;
            _isMatchFound.Value = false;
            _nextMatchSearch.Value = new NextMatchSearchState(NextMatchStage.Looking);
            _state.Value = null;
            _reward.Value = null;
            ForgetCardPlays();
            AskForMatch();
        }

        public void Play(MatchAction action) => Send(action, isRepeat: false);

        public void Concede()
        {
            if (_state.Value is { IsFinished: false })
            {
                _client.SendIfConnected(MessageType.Concede, new Concede(_match.MatchId));
            }
        }

        public void LeaveBeforeTheDeal()
        {
            if (_state.Value == null)
            {
                _client.SendIfConnected(MessageType.QueueLeave, new QueueLeave());
            }
        }

        private void Send(MatchAction action, bool isRepeat)
        {
            var requestId = _client.NextRequestId();
            if (action.Card != null)
            {
                _cardPlays.Add(requestId, (action, isRepeat));
                ShowCardsBeingPlayed();
            }

            var version = _state.Value.Version;
            switch (action.Kind)
            {
                case MatchActionKind.Attack:
                    _client.SendIfConnected(MessageType.Attack, new Attack(version, action.Card), requestId);
                    break;
                case MatchActionKind.Defend:
                    _client.SendIfConnected(MessageType.Defend, new Defend(version, action.AttackCard, action.Card), requestId);
                    break;
                case MatchActionKind.Transfer:
                    _client.SendIfConnected(MessageType.Transfer, new Transfer(version, action.Card), requestId);
                    break;
                case MatchActionKind.Take:
                    _client.SendIfConnected(MessageType.Take, new Take(version), requestId);
                    break;
                case MatchActionKind.Done:
                    _client.SendIfConnected(MessageType.Done, new Done(version), requestId);
                    break;
                case MatchActionKind.TakeBack:
                    _client.SendIfConnected(MessageType.TakeBack, new TakeBack(version), requestId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action.Kind, null);
            }
        }

        private void AskForMatch()
        {
            _lastJoin = _client.NextRequestId();
            _client.SendIfConnected(MessageType.QueueJoin, new QueueJoin(_searchedTable), _lastJoin);
        }

        private void Handle(Envelope envelope)
        {
            switch (envelope.Type)
            {
                case MessageType.Welcome:
                    ReturnToMatchOrLeave(ProtocolSerializer.Deserialize<Welcome>(envelope.Payload).ActiveMatchId);
                    break;
                case MessageType.MatchFound:
                    _match = ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload);
                    _searchedTable = null;
                    _isMatchFound.Value = true;
                    TakeTheSeatOrShowTheOpponentFirst();
                    break;
                case MessageType.QueueRefused when envelope.RequestId == _lastJoin:
                    EndTheSearchOrLeave(ProtocolSerializer.Deserialize<QueueRefused>(envelope.Payload).Reason);
                    break;
                case MessageType.MatchSnapshot:
                    var snapshot = ProtocolSerializer.Deserialize<MatchSnapshot>(envelope.Payload);
                    ForgetCardPlays();
                    _opponentStatus.Value = snapshot.Statuses?[1 - snapshot.View.Seat] ?? SeatStatus.Connected;
                    Show(snapshot.StateVersion, Array.Empty<MatchEvent>(), snapshot.View, snapshot.AvailableActions, snapshot.Clocks);
                    break;
                case MessageType.MatchUpdate:
                    var update = ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload);
                    if (update.Events.Any(static played => played.Kind is MatchEventKind.TrickBeaten or MatchEventKind.CardsTaken))
                    {
                        ForgetCardPlays();
                    }

                    Show(update.StateVersion, update.Events, update.View, update.AvailableActions, update.Clocks);
                    break;
                case MessageType.MatchEnded:
                    var ended = ProtocolSerializer.Deserialize<MatchEnded>(envelope.Payload);
                    if (ended.MatchId == _match?.MatchId)
                    {
                        _reward.Value = ended;
                    }

                    break;
                case MessageType.SeatStatusChanged:
                    _opponentStatus.Value = ProtocolSerializer.Deserialize<SeatStatusChanged>(envelope.Payload).Status;
                    break;
                case MessageType.CommandReply:
                    var reply = ProtocolSerializer.Deserialize<CommandReply>(envelope.Payload);
                    Settle(envelope.RequestId, reply);
                    LogRejection(reply);
                    if (reply is { Outcome: CommandOutcome.Rejected, Reason: RejectionReason.TakeBackUnavailable })
                    {
                        _takeBackRefused.OnNext(Unit.Default);
                    }

                    break;
            }
        }

        private void TakeTheSeatOrShowTheOpponentFirst()
        {
            if (_nextMatchSearch.Value.Stage == NextMatchStage.NotSearching)
            {
                TakeTheSeat();
                return;
            }

            _nextMatchSearch.Value = NextMatchSearchState.Found(_match.Seats[1 - _match.Seat]);
            _takingTheSeat.Disposable = Observable.Timer(OpponentShownFor, _time)
                .Subscribe(this, static (_, match) => match.TakeTheSeatAndWaitAtTheTable());
        }

        private void EndTheSearchOrLeave(QueueRefusalReason reason)
        {
            // The match can end while the request to return to it is on its way; its result stays on screen.
            if (_state.Value is { IsFinished: true })
            {
                return;
            }

            if (reason == QueueRefusalReason.NoRunningMatch)
            {
                _navigation.OpenMainMenu();
                return;
            }

            _nextMatchSearch.Value = new NextMatchSearchState(reason switch
            {
                QueueRefusalReason.RatingTooLow => NextMatchStage.RatingTooLow,
                QueueRefusalReason.NotEnoughCoins => NextMatchStage.NotEnoughCoins,
                _ => NextMatchStage.TableClosed
            });
        }

        private void TakeTheSeatAndWaitAtTheTable()
        {
            TakeTheSeat();
            _nextMatchSearch.Value = new NextMatchSearchState(NextMatchStage.NotSearching);
        }

        private void TakeTheSeat() => _client.SendIfConnected(MessageType.TableReady, new TableReady(_match.MatchId));

        private void ReturnToMatchOrLeave(Guid? activeMatchId)
        {
            if (_state.Value is { IsFinished: true } || IsSearchRefused)
            {
                return;
            }

            if (_match == null || _match.MatchId == activeMatchId)
            {
                AskForMatch();
                return;
            }

            _navigation.OpenMainMenu();
        }

        private void Show(
            int version,
            IReadOnlyList<MatchEvent> events,
            MatchView view,
            IReadOnlyList<MatchAction> availableActions,
            IReadOnlyList<SeatClock> clocks)
        {
            if (_match != null)
            {
                _state.Value = new MatchState(version, events, view, availableActions, clocks?.FirstOrDefault(), _match.Seats[1 - view.Seat]);
                _takingTheSeat.Disposable = null;
                _nextMatchSearch.Value = new NextMatchSearchState(NextMatchStage.NotSearching);
                ForgetCardPlaysOutside(view.Hand);
            }
        }

        // The update that takes an accepted card out of the hand arrives after the reply, and the update that made a command stale before it.
        private void Settle(uint requestId, CommandReply reply)
        {
            if (reply.Outcome == CommandOutcome.Accepted || !_cardPlays.Remove(requestId, out var play))
            {
                return;
            }

            if (reply.Outcome == CommandOutcome.Stale && !play.IsRepeat && _state.Value.AvailableActions.Contains(play.Action))
            {
                Send(play.Action, isRepeat: true);
                return;
            }

            ShowCardsBeingPlayed();
        }

        private void ForgetCardPlaysOutside(IReadOnlyCollection<Card> hand)
        {
            foreach (var (requestId, play) in _cardPlays.ToArray())
            {
                if (!hand.Contains(play.Action.Card))
                {
                    _cardPlays.Remove(requestId);
                }
            }

            ShowCardsBeingPlayed();
        }

        private void ForgetCardPlays()
        {
            _cardPlays.Clear();
            ShowCardsBeingPlayed();
        }

        private void ShowCardsBeingPlayed() => _cardsBeingPlayed.Value = _cardPlays.Values.Select(static play => play.Action.Card).ToArray();

        private void LogRejection(CommandReply reply)
        {
            if (reply.Outcome == CommandOutcome.Rejected)
            {
                _logger.LogWarning(nameof(MatchService), $"The server rejected a command: {reply.Reason}");
            }
        }
    }
}
