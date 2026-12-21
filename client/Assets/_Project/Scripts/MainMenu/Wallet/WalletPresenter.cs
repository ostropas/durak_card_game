using Durak.Client.Core.Lifetime;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.UI.Widgets;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Wallet
{
    public sealed class WalletPresenter : IInitializable
    {
        private readonly IWalletView _view;
        private readonly IProfileModel _profile;
        private readonly IWalletModel _wallet;
        private readonly MainMenuNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public WalletPresenter(
            IWalletView view,
            IProfileModel profile,
            IWalletModel wallet,
            MainMenuNavigation navigation,
            IScopeLifetime lifetime)
        {
            _view = view;
            _profile = profile;
            _wallet = wallet;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _profile.Profile
                .Subscribe(_view.Points, static (profile, points) => points.SetAmount(profile.Rating))
                .AddTo(_lifetime);

            _wallet.Coins
                .Subscribe(_view.Gold, static (coins, gold) => gold.SetAmount(coins))
                .AddTo(_lifetime);

            _view.Gold.AddClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.Open(MainMenuTab.Shop))
                .AddTo(_lifetime);
        }
    }
}
