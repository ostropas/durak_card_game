using Durak.Client.UI.Widgets;
using UnityEngine;

namespace Durak.Client.MainMenu.Wallet
{
    [DisallowMultipleComponent]
    public sealed class WalletView : MonoBehaviour, IWalletView
    {
        [SerializeField] private CurrencyPill _points;
        [SerializeField] private CurrencyPill _gold;

        public ICurrencyPillView Points => _points;
        public ICurrencyPillView Gold => _gold;
    }
}
