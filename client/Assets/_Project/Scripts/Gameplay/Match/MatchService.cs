using System;
using System.Collections.Generic;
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
        private readonly IRealtimeClient _client;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;
        private Guid? _matchId;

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

        public void Dispose() => _state.Dispose();

        public void Join()
        {
            _matchId = null;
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
                    _matchId = ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload).MatchId;
                    break;
                case MessageType.MatchSnapshot:
                    var snapshot = ProtocolSerializer.Deserialize<MatchSnapshot>(envelope.Payload);
                    Show(snapshot.StateVersion, snapshot.View, snapshot.AvailableActions);
                    break;
                case MessageType.MatchUpdate:
                    var update = ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload);
                    Show(update.StateVersion, update.View, update.AvailableActions);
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

            if (_matchId == null || _matchId == activeMatchId)
            {
                AskForMatch();
                return;
            }

            _navigation.OpenMainMenu();
        }

        private void Show(int version, MatchView view, IReadOnlyList<MatchAction> availableActions)
        {
            if (_matchId != null)
            {
                _state.Value = new MatchState(version, view, availableActions);
            }
        }

        private void Report(CommandReply reply)
        {
            if (reply.Outcome == CommandOutcome.Rejected)
            {
                _logger.LogWarning(nameof(MatchService), $"The server rejected a command: {reply.Reason}");
            }
        }
    }
}
