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

        // The Gameplay scene has no such button yet.
        public Observable<Unit> TakeBackClicked => _takeBack ? _takeBack.Clicked : Observable.Empty<Unit>();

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

        public void HideTakeBack()
        {
            if (_takeBack)
            {
                _takeBack.gameObject.SetActive(false);
            }
        }
    }
}
