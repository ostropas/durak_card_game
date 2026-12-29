using Durak.Client.UI.Widgets;

namespace Durak.Client.MainMenu.Wallet
{
    public interface IWalletView
    {
        ICurrencyPillView Gold { get; }
        ICurrencyPillView Crystals { get; }
    }
}
