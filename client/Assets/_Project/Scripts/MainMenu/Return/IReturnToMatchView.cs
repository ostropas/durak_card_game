using R3;

namespace Durak.Client.MainMenu.Return
{
    public interface IReturnToMatchView
    {
        Observable<Unit> ReturnClicked { get; }
        Observable<Unit> LeaveClicked { get; }

        void SetLeaveEnabled(bool enabled);
    }
}
