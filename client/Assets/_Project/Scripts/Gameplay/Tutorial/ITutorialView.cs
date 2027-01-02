using R3;

namespace Durak.Client.Gameplay.Tutorial
{
    public interface ITutorialView
    {
        Observable<Unit> NextClicked { get; }
        void Show(TutorialHint hint, string title, string body, string whatToDo);
        void Hide();
    }
}
