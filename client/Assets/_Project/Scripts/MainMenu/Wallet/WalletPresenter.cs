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
        private readonly IWalletModel _wallet;
        private readonly MainMenuNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public WalletPresenter(
            IWalletView view,
            IWalletModel wallet,
            MainMenuNavigation navigation,
            IScopeLifetime lifetime)
        {
            _view = view;
            _wallet = wallet;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _wallet.Coins
                .Subscribe(_view.Gold, static (coins, gold) => gold.SetAmount(coins))
                .AddTo(_lifetime);

            _wallet.Crystals
                .Subscribe(_view.Crystals, static (amount, crystals) => crystals.SetAmount(amount))
                .AddTo(_lifetime);

            _view.Crystals.AddClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenCrystals())
                .AddTo(_lifetime);
        }
    }
}
