using Durak.Contracts;
using R3;

namespace Durak.Client.MainMenu.Profile
{
    public interface IProfileView
    {
        Observable<string> NameChanged { get; }
        Observable<AvatarId> AvatarClicked { get; }
        Observable<Unit> SaveClicked { get; }

        void SetName(string playerName);
        void SelectAvatar(AvatarId avatar);
        void SetSaveEnabled(bool enabled);
        void SetFailed(bool failed);
    }
}
