namespace Durak.Client.UI.Widgets
{
    public interface IPlayerHeaderView
    {
        void SetName(string playerName);
        void SetLevel(int level, float progress);
    }
}
