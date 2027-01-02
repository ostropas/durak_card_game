using R3;

namespace Durak.Client.MainMenu.Tutorial
{
    public interface ITutorialInviteView
    {
        Observable<Unit> SkipClicked { get; }
        void Show();
        void Hide();
    }
}
