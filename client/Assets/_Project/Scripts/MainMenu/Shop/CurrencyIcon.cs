using Durak.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.MainMenu.Shop
{
    [DisallowMultipleComponent]
    public sealed class CurrencyIcon : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Sprite _coin;
        [SerializeField] private Sprite _crystal;

        public void Show(Currency? currencyOrNullToHide)
        {
            gameObject.SetActive(currencyOrNullToHide != null);
            _icon.sprite = currencyOrNullToHide == Currency.Crystals ? _crystal : _coin;
        }
    }
}
