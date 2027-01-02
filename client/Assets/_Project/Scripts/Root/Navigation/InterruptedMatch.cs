using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Root.Navigation
{
    public sealed class InterruptedMatch : IInitializable, IDisposable
    {
        private readonly ReactiveProperty<Guid?> _id = new();
        private readonly IRealtimeClient _client;
        private readonly IScopeLifetime _lifetime;

        public InterruptedMatch(IRealtimeClient client, IScopeLifetime lifetime)
        {
            _client = client;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<Guid?> Id => _id;

        public void Initialize()
        {
            var runningMatchAtEachConnect = _client.Received
                .Where(static envelope => envelope.Type == MessageType.Welcome)
                .Select(static envelope => MatchToReturnToOrNull(ProtocolSerializer.Deserialize<Welcome>(envelope.Payload)))
                .Share();

            var runningMatchAtLaunch = runningMatchAtEachConnect.Take(1);
            runningMatchAtLaunch
                .Subscribe(_id, static (match, id) => id.Value = match)
                .AddTo(_lifetime);

            var anotherMatchOrNoneLater = runningMatchAtEachConnect
                .Skip(1)
                .Where(_id, static (match, id) => match != id.Value);
            anotherMatchOrNoneLater
                .Subscribe(this, static (_, interrupted) => interrupted.Settle())
                .AddTo(_lifetime);

            var endOfTheMatch = _client.Received
                .Where(_id, static (envelope, id) => envelope.Type == MessageType.MatchUpdate && id.Value != null)
                .Where(static envelope => ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload).View.Phase == MatchPhase.Finished);
            endOfTheMatch
                .Subscribe(this, static (_, interrupted) => interrupted.Settle())
                .AddTo(_lifetime);
        }

        // At quit Unity does not order the disposal of scopes in different scenes, so a scene scope may settle after Root is gone.
        public void Settle()
        {
            if (!_id.IsDisposed)
            {
                _id.Value = null;
            }
        }

        public void Dispose() => _id.Dispose();

        // The tutorial starts from the beginning instead.
        private static Guid? MatchToReturnToOrNull(Welcome welcome) => welcome.IsTutorialActive ? null : welcome.ActiveMatchId;
    }
}
