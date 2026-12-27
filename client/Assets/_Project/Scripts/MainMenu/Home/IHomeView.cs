using R3;

namespace Durak.Client.MainMenu.Home
{
    public interface IHomeView
    {
        Observable<Unit> QuickMatchClicked { get; }
        Observable<Unit> ChangeRulesClicked { get; }
        void ShowQuickMatch(string caption, bool available);
        void PlayOpening();
    }
}
