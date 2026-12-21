using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Initialization;

namespace Durak.Client.Root.Player
{
    // Stands in for the profile the server will send after sign-in.
    public sealed class GuestProfileStep : IInitializationStep
    {
        private const string GuestName = "Guest";
        private const int StartingLevel = 1;
        private const int StartingRating = 1000;
        private const long StartingCoins = 1000;

        private readonly ProfileModel _profile;
        private readonly WalletModel _wallet;

        public GuestProfileStep(ProfileModel profile, WalletModel wallet)
        {
            _profile = profile;
            _wallet = wallet;
        }

        public UniTask Run(CancellationToken cancellation)
        {
            _profile.Set(new PlayerProfile(GuestName, StartingLevel, 0f, StartingRating));
            _wallet.Set(StartingCoins);
            return UniTask.CompletedTask;
        }
    }
}
