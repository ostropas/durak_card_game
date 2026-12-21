using System;
using R3;

namespace Durak.Client.Root.Player
{
    public sealed class ProfileModel : IProfileModel, IDisposable
    {
        private readonly ReactiveProperty<PlayerProfile> _profile = new(new PlayerProfile(string.Empty, 0, 0f, 0));

        public ReadOnlyReactiveProperty<PlayerProfile> Profile => _profile;

        internal void Set(PlayerProfile profile) => _profile.Value = profile;

        public void Dispose() => _profile.Dispose();
    }
}
