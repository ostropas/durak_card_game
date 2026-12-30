using Durak.Client.MainMenu.Payments;
using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Shop
{
    [DisallowMultipleComponent]
    public sealed class PackCell : MonoBehaviour
    {
        [SerializeField] private UiButton _button;
        [SerializeField] private CrystalPile _pile;
        [SerializeField] private TMP_Text _amount;
        [SerializeField] private GameObject _available;
        [SerializeField] private TMP_Text _price;
        [SerializeField] private GameObject _unavailable;
        [SerializeField] private TMP_Text _unavailablePrice;

        public Observable<Unit> Clicked => _button.Clicked;

        public void Show(PackGoods pack)
        {
            _pile.Show(pack.Crystals);
            _amount.text = AmountFormat.Grouped(pack.Crystals);
            _price.text = pack.Price;
            _unavailablePrice.text = pack.Price;
            _available.SetActive(pack.IsAvailable);
            _unavailable.SetActive(!pack.IsAvailable);
            _button.SetInteractable(pack.IsAvailable);
        }
    }
}
