using R3;

namespace Durak.Client.Gameplay.Result
{
    public interface IResultView
    {
        Observable<Unit> PlayAgainClicked { get; }
        Observable<Unit> MainMenuClicked { get; }
        void Show(string title, string details);
        void ShowReward(string reward);
        void Hide();
    }
}
