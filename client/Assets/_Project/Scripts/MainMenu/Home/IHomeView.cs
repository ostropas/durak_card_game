using R3;

namespace Durak.Client.MainMenu.Home
{
    public interface IHomeView
    {
        Observable<int> TableRequested { get; }
        Observable<Unit> PlayClicked { get; }
        void ShowTable(int index, int prize, bool locked);
        void OpenAt(int index);
        void TurnTo(int index);
        void ShowPlay(string entry);
        void ShowUnavailable(string reason, string detail);
    }
}
