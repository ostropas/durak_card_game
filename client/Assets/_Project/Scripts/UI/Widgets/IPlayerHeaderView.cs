using Durak.Contracts;
using R3;

namespace Durak.Client.UI.Widgets
{
    public interface IPlayerHeaderView
    {
        Observable<Unit> Clicked { get; }
        void SetName(string playerName);
        void SetAvatar(AvatarId avatar);
        void SetRating(int rating);
    }
}
