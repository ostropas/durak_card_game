using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class CurrencyPill : MonoBehaviour, ICurrencyPillView
    {
        [SerializeField] private TMP_Text _amount;
        [SerializeField] private UiButton _add;

        public Observable<Unit> AddClicked => _add ? _add.Clicked : Observable.Empty<Unit>();

        public void SetAmount(long amount) => _amount.SetText(AmountFormat.Grouped(amount));
    }
}
