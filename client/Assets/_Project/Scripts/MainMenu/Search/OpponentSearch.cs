using System;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Search
{
    public sealed class OpponentSearch : IInitializable, IDisposable
    {
        public static readonly TimeSpan OpponentShownFor = TimeSpan.FromSeconds(1.2);

        private readonly ReactiveProperty<SearchStage> _stage = new(SearchStage.Idle);
        private readonly SerialDisposable _opening = new();
        private readonly IRealtimeClient _client;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;

        public OpponentSearch(
            IRealtimeClient client,
            IConnectionStatusModel connection,
            ISceneNavigation navigation,
            TimeProvider time,
            IScopeLifetime lifetime)
        {
            _client = client;
            _connection = connection;
            _navigation = navigation;
            _time = time;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<SearchStage> Stage => _stage;

        public void Initialize()
        {
            _client.Received
                .Subscribe(this, static (envelope, search) => search.Handle(envelope))
                .AddTo(_lifetime);

            _connection.Status
                .Where(static status => status is ConnectionStatus.SignInFailed or ConnectionStatus.UpdateRequired or ConnectionStatus.SignedInElsewhere)
                .Subscribe(this, static (_, search) => search.Cancel())
                .AddTo(_lifetime);
        }

        public void Dispose()
        {
            if (_stage.Value == SearchStage.Looking)
            {
                LeaveTheQueue();
            }

            _opening.Dispose();
            _stage.Dispose();
        }

        public void Start()
        {
            if (_stage.Value != SearchStage.Idle)
            {
                return;
            }

            _stage.Value = SearchStage.Looking;
            AskForMatch();
        }

        // A found match is not left from here: the table asks for it again, and leaving would hand the seat to a bot.
        public void Cancel()
        {
            if (_stage.Value != SearchStage.Looking)
            {
                return;
            }

            LeaveTheQueue();
            _stage.Value = SearchStage.Idle;
        }

        private void LeaveTheQueue() => _client.SendIfConnected(MessageType.QueueLeave, new QueueLeave());

        private void AskForMatch() => _client.SendIfConnected(MessageType.QueueJoin, new QueueJoin());

        private void Handle(Envelope envelope)
        {
            switch (_stage.Value, envelope.Type)
            {
                case (SearchStage.Looking, MessageType.Welcome):
                    AskAgainOrOpenTheMatch(ProtocolSerializer.Deserialize<Welcome>(envelope.Payload).ActiveMatchId);
                    break;
                case (SearchStage.Looking, MessageType.MatchFound):
                    var match = ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload);
                    _stage.Value = match.Seats.Any(static seat => seat.IsBot) ? SearchStage.FoundBot : SearchStage.FoundPlayer;
                    _opening.Disposable = Observable.Timer(OpponentShownFor, _time)
                        .Subscribe(_navigation, static (_, navigation) => navigation.OpenGameplay());
                    break;
                case (SearchStage.FoundPlayer or SearchStage.FoundBot, MessageType.MatchSnapshot):
                    OpenTheRunningMatch();
                    break;
            }
        }

        private void AskAgainOrOpenTheMatch(Guid? foundWhileOffline)
        {
            if (foundWhileOffline == null)
            {
                AskForMatch();
                return;
            }

            OpenTheRunningMatch();
        }

        private void OpenTheRunningMatch()
        {
            _opening.Disposable = null;
            _stage.Value = SearchStage.Idle;
            _navigation.OpenGameplay();
        }
    }
}
