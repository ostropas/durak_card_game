using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Root.Navigation
{
    // Only the first Welcome after the launch counts: a player who reconnects in the main menu has left the match on purpose.
    public sealed class RunningMatchReturn : IInitializable
    {
        private readonly IRealtimeClient _client;
        private readonly ISceneNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public RunningMatchReturn(IRealtimeClient client, ISceneNavigation navigation, IScopeLifetime lifetime)
        {
            _client = client;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _client.Received
                .Where(static envelope => envelope.Type == MessageType.Welcome)
                .Take(1)
                .Where(static envelope => ProtocolSerializer.Deserialize<Welcome>(envelope.Payload).ActiveMatchId != null)
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenGameplay())
                .AddTo(_lifetime);
    }
}
