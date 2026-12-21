using Durak.Client.UI.Widgets;

namespace Durak.Client.MainMenu.Wallet
{
    public interface IWalletView
    {
        ICurrencyPillView Points { get; }
        ICurrencyPillView Gold { get; }
    }
}
