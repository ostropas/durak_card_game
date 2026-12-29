namespace Durak.Client.UI.Widgets
{
    public interface IPlayerHeaderView
    {
        void SetName(string playerName);
        void SetLevel(string level, float progress);
    }
}
