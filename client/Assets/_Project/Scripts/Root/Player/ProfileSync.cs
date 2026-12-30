using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Root.Player
{
    public sealed class ProfileSync : IInitializable
    {
        private readonly IRealtimeClient _client;
        private readonly IProfileStore _store;
        private readonly ProfileModel _profile;
        private readonly WalletModel _wallet;
        private readonly IScopeLifetime _lifetime;
        private int _receivedVersion;

        public ProfileSync(IRealtimeClient client, IProfileStore store, ProfileModel profile, WalletModel wallet, IScopeLifetime lifetime)
        {
            _client = client;
            _store = store;
            _profile = profile;
            _wallet = wallet;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            Show(_store.Load());

            _client.Received
                .Where(static envelope => envelope.Type == MessageType.ProfileChanged)
                .Select(static envelope => ProtocolSerializer.Deserialize<ProfileChanged>(envelope.Payload))
                .Subscribe(this, static (profile, sync) => sync.Receive(profile))
                .AddTo(_lifetime);
        }

        private void Receive(ProfileChanged profile)
        {
            if (profile.Version < _receivedVersion)
            {
                return;
            }

            _receivedVersion = profile.Version;
            Show(profile);
            _store.Save(profile);
        }

        private void Show(ProfileChanged profile)
        {
            _profile.Set(new PlayerProfile(profile.Nickname, profile.Avatar, profile.Rating, profile.CardBack, profile.Felt));
            _wallet.Set(profile.Coins, profile.Crystals);
        }
    }
}
