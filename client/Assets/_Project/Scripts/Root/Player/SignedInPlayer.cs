using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Root.Player
{
    public sealed class SignedInPlayer : IInitializable
    {
        private readonly IRealtimeClient _client;
        private readonly IScopeLifetime _lifetime;

        public SignedInPlayer(IRealtimeClient client, IScopeLifetime lifetime)
        {
            _client = client;
            _lifetime = lifetime;
        }

        public Guid? IdOrNull { get; private set; }

        public void Initialize() =>
            _client.Received
                .Where(static envelope => envelope.Type == MessageType.Welcome)
                .Select(static envelope => ProtocolSerializer.Deserialize<Welcome>(envelope.Payload).PlayerId)
                .Subscribe(this, static (id, player) => player.IdOrNull = id)
                .AddTo(_lifetime);
    }
}
