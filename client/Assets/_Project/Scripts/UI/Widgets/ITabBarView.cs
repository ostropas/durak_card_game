using R3;

namespace Durak.Client.UI.Widgets
{
    public interface ITabBarView
    {
        Observable<int> TabClicked { get; }

        void Select(int index);
        void SetBadge(int index, int count);
    }
}
