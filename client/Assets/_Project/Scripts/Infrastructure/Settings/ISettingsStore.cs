namespace Durak.Client.Infrastructure.Settings
{
    public interface ISettingsStore
    {
        GameSettings Load();
        void Save(GameSettings settings);
    }
}
