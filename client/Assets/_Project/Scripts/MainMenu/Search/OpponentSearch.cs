using System;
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

        private readonly ReactiveProperty<SearchState> _state = new(new SearchState(SearchStage.Idle));
        private readonly SerialDisposable _opening = new();
        private readonly IRealtimeClient _client;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private QueueJoin _join;
        private uint _lastJoin;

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

        public ReadOnlyReactiveProperty<SearchState> State => _state;

        public void Initialize()
        {
            _client.Received
                .Subscribe(this, static (envelope, search) => search.Handle(envelope))
                .AddTo(_lifetime);

            _connection.Status
                .Where(this, static (status, search) => search.EndsWith(status))
                .Subscribe(this, static (_, search) => search.Cancel())
                .AddTo(_lifetime);
        }

        public void Dispose()
        {
            if (_state.Value.Stage == SearchStage.Looking)
            {
                LeaveTheQueue();
            }

            _opening.Dispose();
            _state.Dispose();
        }

        public void Start(int tableId) => Look(new QueueJoin(tableId));

        public void StartTutorial(int tableId) => Look(new QueueJoin(tableId, WantsTutorial: true));

        // A found match is not left from here: the table asks for it again, and leaving would hand the seat to a bot.
        public void Cancel()
        {
            switch (_state.Value.Stage)
            {
                case SearchStage.Looking:
                    LeaveTheQueue();
                    _state.Value = new SearchState(SearchStage.Idle);
                    break;
                case SearchStage.TableClosed or SearchStage.RatingTooLow or SearchStage.NotEnoughCoins:
                    _state.Value = new SearchState(SearchStage.Idle);
                    break;
            }
        }

        // A search for the tutorial has no cancel button, so waiting for the connection would hold the player in it.
        private bool EndsWith(ConnectionStatus status) =>
            status is ConnectionStatus.SignInFailed or ConnectionStatus.UpdateRequired or ConnectionStatus.SignedInElsewhere
            || (_state.Value.IsForTutorial && status != ConnectionStatus.Connected);

        private void Look(QueueJoin join)
        {
            if (_state.Value.Stage != SearchStage.Idle)
            {
                return;
            }

            _join = join;
            _state.Value = new SearchState(SearchStage.Looking, isForTutorial: join.WantsTutorial);
            AskForMatch();
        }

        private void LeaveTheQueue() => _client.SendIfConnected(MessageType.QueueLeave, new QueueLeave());

        private void AskForMatch()
        {
            _lastJoin = _client.NextRequestId();
            _client.SendIfConnected(MessageType.QueueJoin, _join, _lastJoin);
        }

        private void Handle(Envelope envelope)
        {
            switch (_state.Value.Stage, envelope.Type)
            {
                case (SearchStage.Looking, MessageType.Welcome):
                    AskAgainOrOpenTheMatch(ProtocolSerializer.Deserialize<Welcome>(envelope.Payload));
                    break;
                case (SearchStage.Looking, MessageType.MatchFound):
                    var match = ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload);
                    _state.Value = SearchState.Found(match.Seats[1 - match.Seat]);
                    _opening.Disposable = Observable.Timer(OpponentShownFor, _time)
                        .Subscribe(_navigation, static (_, navigation) => navigation.OpenGameplay());
                    break;
                // A refusal of a cancelled search, or of the table that was open before the menu, can still be on its way.
                case (SearchStage.Looking, MessageType.QueueRefused) when envelope.RequestId == _lastJoin:
                    _state.Value = new SearchState(Refused(ProtocolSerializer.Deserialize<QueueRefused>(envelope.Payload).Reason));
                    break;
                case (SearchStage.FoundPlayer or SearchStage.FoundBot, MessageType.MatchSnapshot):
                    _opening.Disposable = null;
                    _navigation.OpenGameplay();
                    break;
            }
        }

        private static SearchStage Refused(QueueRefusalReason reason) => reason switch
        {
            QueueRefusalReason.RatingTooLow => SearchStage.RatingTooLow,
            QueueRefusalReason.NotEnoughCoins => SearchStage.NotEnoughCoins,
            _ => SearchStage.TableClosed
        };

        private void AskAgainOrOpenTheMatch(Welcome welcome)
        {
            // The tutorial can be the one from before the launch, and it always starts from its first card.
            if (welcome.ActiveMatchId == null || welcome.IsTutorialActive)
            {
                AskForMatch();
                return;
            }

            _state.Value = new SearchState(SearchStage.FoundWhileOffline);
            _navigation.OpenGameplay();
        }
    }
}
