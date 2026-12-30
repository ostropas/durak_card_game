using R3;

namespace Durak.Client.Root.Player
{
    public interface IWalletModel
    {
        ReadOnlyReactiveProperty<long> Coins { get; }
        ReadOnlyReactiveProperty<long> Crystals { get; }
    }
}
