using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Payments
{
    [DisallowMultipleComponent]
    public sealed class PaymentView : MonoBehaviour, IPaymentView
    {
        [SerializeField] private WindowFrame _frame;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private CrystalPile _pile;
        [SerializeField] private TMP_Text _sum;
        [SerializeField] private TMP_Text _message;
        [SerializeField] private UiButton _ok;

        public Observable<Unit> OkClicked => _ok.Clicked;

        public void Show(int crystals, string title, string sum, string message)
        {
            _pile.Show(crystals);
            _title.text = title;
            _sum.text = sum;
            _message.text = message;
        }

        public void SetClosable(bool closable)
        {
            _frame.SetClosable(closable);
            _ok.gameObject.SetActive(closable);
        }
    }
}
