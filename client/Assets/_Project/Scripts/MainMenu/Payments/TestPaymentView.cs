using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Payments
{
    [DisallowMultipleComponent]
    public sealed class TestPaymentView : MonoBehaviour, ITestPaymentView
    {
        [SerializeField] private CrystalPile _pile;
        [SerializeField] private TMP_Text _sum;
        [SerializeField] private TMP_Text _costs;
        [SerializeField] private UiButton _pay;
        [SerializeField] private TMP_Text _price;
        [SerializeField] private UiButton _cancel;

        public Observable<Unit> PayClicked => _pay.Clicked;
        public Observable<Unit> CancelClicked => _cancel.Clicked;

        public void Show(int crystals, string sum, string costs, string price)
        {
            _pile.Show(crystals);
            _sum.text = sum;
            _costs.text = costs;
            _price.text = price;
        }
    }
}
