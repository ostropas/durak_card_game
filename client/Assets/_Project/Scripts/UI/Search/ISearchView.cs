using R3;

namespace Durak.Client.UI.Search
{
    public interface ISearchView
    {
        Observable<Unit> CancelClicked { get; }
        void Hide();
        void ShowLooking();
        void ShowOpponent(string opponentName);
        void ShowRefusal(string reason, string leave);
    }
}
