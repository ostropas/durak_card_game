using R3;

namespace Durak.Client.Gameplay.ActionBar
{
    public interface IActionBarView
    {
        Observable<Unit> ActionClicked { get; }
        void ShowStatus(string status);
        void ShowAction(string label);
        void HideAction();
    }
}
