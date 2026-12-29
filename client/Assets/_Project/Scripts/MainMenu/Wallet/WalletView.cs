using Durak.Client.UI.Widgets;
using UnityEngine;

namespace Durak.Client.MainMenu.Wallet
{
    [DisallowMultipleComponent]
    public sealed class WalletView : MonoBehaviour, IWalletView
    {
        [SerializeField] private CurrencyPill _gold;
        [SerializeField] private CurrencyPill _crystals;

        public ICurrencyPillView Gold => _gold;
        public ICurrencyPillView Crystals => _crystals;
    }
}
