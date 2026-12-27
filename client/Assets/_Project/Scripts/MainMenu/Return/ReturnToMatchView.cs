using Durak.Client.UI.Widgets;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Return
{
    [DisallowMultipleComponent]
    public sealed class ReturnToMatchView : MonoBehaviour, IReturnToMatchView
    {
        [SerializeField] private UiButton _return;
        [SerializeField] private UiButton _leave;

        public Observable<Unit> ReturnClicked => _return.Clicked;
        public Observable<Unit> LeaveClicked => _leave.Clicked;

        public void SetLeaveEnabled(bool enabled) => _leave.SetInteractable(enabled);
    }
}
