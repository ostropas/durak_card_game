namespace Durak.Client.Infrastructure.Settings
{
    public interface ISettingsService
    {
        void SetMusicVolume(float volume);
        void SetEffectsVolume(float volume);
        void SetVibration(bool on);
        void SetPerformanceMode(bool on);
    }
}
