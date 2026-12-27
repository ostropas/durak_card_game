using R3;

namespace Durak.Client.Gameplay.Leave
{
    public interface ILeaveMatchView
    {
        Observable<Unit> LeaveClicked { get; }
        Observable<Unit> StayClicked { get; }
    }
}
