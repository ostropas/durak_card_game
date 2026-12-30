using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.ActionBar
{
    public interface IActionBarView
    {
        Observable<Unit> ActionClicked { get; }
        Observable<Unit> TakeBackClicked { get; }
        void SetAvatar(AvatarId avatar);
        void ShowStatus(string status);
        void ShowAction(string label);
        void HideAction();
        void ShowTakeBack(string label);
        void HideTakeBack();
    }
}
