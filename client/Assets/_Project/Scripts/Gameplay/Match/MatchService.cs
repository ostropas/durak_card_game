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
        private readonly ReactiveProperty<MatchState> _state = new();
        private readonly ReactiveProperty<SeatStatus> _opponentStatus = new();
        private readonly Subject<Unit> _playRejected = new();
        private readonly IRealtimeClient _client;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;
        private MatchFound _match;

        public MatchService(
            IRealtimeClient client,
            IConnectionStatusModel connection,
            ISceneNavigation navigation,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _client = client;
            _connection = connection;
            _navigation = navigation;
            _logger = logger;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<MatchState> State => _state;
        public ReadOnlyReactiveProperty<SeatStatus> OpponentStatus => _opponentStatus;
        public Observable<Unit> PlayRejected => _playRejected;

        public void Initialize()
        {
            _client.Received
                .Subscribe(this, static (envelope, match) => match.Handle(envelope))
                .AddTo(_lifetime);

            _connection.Status
                .Where(static status => status is ConnectionStatus.SignInFailed or ConnectionStatus.UpdateRequired or ConnectionStatus.SignedInElsewhere)
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenMainMenu())
                .AddTo(_lifetime);

            Join();
        }

        public void Dispose()
        {
            if (_state.Value is not { IsFinished: true })
            {
                _client.SendIfConnected(MessageType.QueueLeave, new QueueLeave());
            }

            _state.Dispose();
            _opponentStatus.Dispose();
            _playRejected.Dispose();
        }

        public void Join()
        {
            _match = null;
            _state.Value = null;
            AskForMatch();
        }

        public void Play(MatchAction action)
        {
            var version = _state.Value.Version;
            switch (action.Kind)
            {
                case MatchActionKind.Attack:
                    _client.SendIfConnected(MessageType.Attack, new Attack(version, action.Card));
                    break;
                case MatchActionKind.Defend:
                    _client.SendIfConnected(MessageType.Defend, new Defend(version, action.AttackCard, action.Card));
                    break;
                case MatchActionKind.Take:
                    _client.SendIfConnected(MessageType.Take, new Take(version));
                    break;
                case MatchActionKind.Done:
                    _client.SendIfConnected(MessageType.Done, new Done(version));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action.Kind, null);
            }
        }

        private void AskForMatch() => _client.SendIfConnected(MessageType.QueueJoin, new QueueJoin());

        private void Handle(Envelope envelope)
        {
            switch (envelope.Type)
            {
                case MessageType.Welcome:
                    ReturnToMatchOrLeave(ProtocolSerializer.Deserialize<Welcome>(envelope.Payload).ActiveMatchId);
                    break;
                case MessageType.MatchFound:
                    _match = ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload);
                    break;
                case MessageType.MatchSnapshot:
                    var snapshot = ProtocolSerializer.Deserialize<MatchSnapshot>(envelope.Payload);
                    _opponentStatus.Value = snapshot.Statuses?[1 - snapshot.View.Seat] ?? SeatStatus.Connected;
                    Show(snapshot.StateVersion, Array.Empty<MatchEvent>(), snapshot.View, snapshot.AvailableActions, snapshot.Clocks);
                    break;
                case MessageType.MatchUpdate:
                    var update = ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload);
                    Show(update.StateVersion, update.Events, update.View, update.AvailableActions, update.Clocks);
                    break;
                case MessageType.SeatStatusChanged:
                    _opponentStatus.Value = ProtocolSerializer.Deserialize<SeatStatusChanged>(envelope.Payload).Status;
                    break;
                case MessageType.CommandReply:
                    Report(ProtocolSerializer.Deserialize<CommandReply>(envelope.Payload));
                    break;
            }
        }

        private void ReturnToMatchOrLeave(Guid? activeMatchId)
        {
            if (_state.Value is { IsFinished: true })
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
                var isOpponentBot = _match.Seats[1 - view.Seat].IsBot;
                _state.Value = new MatchState(version, events, view, availableActions, clocks?.FirstOrDefault(), isOpponentBot);
            }
        }

        private void Report(CommandReply reply)
        {
            if (reply.Outcome == CommandOutcome.Rejected)
            {
                _logger.LogWarning(nameof(MatchService), $"The server rejected a command: {reply.Reason}");
                _playRejected.OnNext(Unit.Default);
            }
        }
    }
}
