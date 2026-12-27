using Durak.Client.UI.Widgets;
using R3;
using UnityEngine;

namespace Durak.Client.Gameplay.Leave
{
    [DisallowMultipleComponent]
    public sealed class LeaveMatchView : MonoBehaviour, ILeaveMatchView
    {
        [SerializeField] private UiButton _leave;
        [SerializeField] private UiButton _stay;

        public Observable<Unit> LeaveClicked => _leave.Clicked;
        public Observable<Unit> StayClicked => _stay.Clicked;
    }
}
