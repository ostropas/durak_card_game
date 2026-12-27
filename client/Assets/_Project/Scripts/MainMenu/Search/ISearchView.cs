using R3;

namespace Durak.Client.MainMenu.Search
{
    public interface ISearchView
    {
        Observable<Unit> CancelClicked { get; }
        void Hide();
        void ShowLooking();
        void ShowOpponent(string opponentName);
    }
}
