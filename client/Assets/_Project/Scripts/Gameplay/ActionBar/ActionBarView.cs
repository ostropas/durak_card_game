using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.Gameplay.ActionBar
{
    [DisallowMultipleComponent]
    public sealed class ActionBarView : MonoBehaviour, IActionBarView
    {
        [SerializeField] private TMP_Text _status;
        [SerializeField] private UiButton _action;
        [SerializeField] private TMP_Text _actionLabel;
        [SerializeField] private UiButton _takeBack;
        [SerializeField] private TMP_Text _takeBackLabel;

        public Observable<Unit> ActionClicked => _action.Clicked;

        public Observable<Unit> TakeBackClicked => _takeBack.Clicked;

        public void ShowStatus(string status) => _status.text = status;

        public void ShowAction(string label)
        {
            _actionLabel.text = label;
            _action.gameObject.SetActive(true);
        }

        public void HideAction() => _action.gameObject.SetActive(false);

        public void ShowTakeBack(string label)
        {
            _takeBackLabel.text = label;
            _takeBack.gameObject.SetActive(true);
        }

        public void HideTakeBack() => _takeBack.gameObject.SetActive(false);
    }
}
