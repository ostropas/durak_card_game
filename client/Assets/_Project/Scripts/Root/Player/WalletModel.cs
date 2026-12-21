using System;
using R3;

namespace Durak.Client.Root.Player
{
    public sealed class WalletModel : IWalletModel, IDisposable
    {
        private readonly ReactiveProperty<long> _coins = new(0);

        public ReadOnlyReactiveProperty<long> Coins => _coins;

        internal void Set(long coins) => _coins.Value = coins;

        public void Dispose() => _coins.Dispose();
    }
}
