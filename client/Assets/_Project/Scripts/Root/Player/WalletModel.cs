using System;
using R3;

namespace Durak.Client.Root.Player
{
    public sealed class WalletModel : IWalletModel, IDisposable
    {
        private readonly ReactiveProperty<long> _coins = new(0);
        private readonly ReactiveProperty<long> _crystals = new(0);

        public ReadOnlyReactiveProperty<long> Coins => _coins;
        public ReadOnlyReactiveProperty<long> Crystals => _crystals;

        internal void Set(long coins, long crystals)
        {
            _coins.Value = coins;
            _crystals.Value = crystals;
        }

        public void Dispose()
        {
            _coins.Dispose();
            _crystals.Dispose();
        }
    }
}
