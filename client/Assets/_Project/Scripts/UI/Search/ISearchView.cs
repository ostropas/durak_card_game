using Durak.Contracts;
using R3;

namespace Durak.Client.UI.Search
{
    public interface ISearchView
    {
        Observable<Unit> CancelClicked { get; }
        void SetPlayer(AvatarId avatar);
        void Hide();
        void ShowLooking(bool canCancel);
        void ShowOpponent(string opponentName, AvatarId? avatarOrNullForBot);
        void ShowRefusal(string reason, string leave);
    }
}
