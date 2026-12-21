using R3;

namespace Durak.Client.Infrastructure.Settings
{
    public interface ISettingsModel
    {
        ReadOnlyReactiveProperty<float> MusicVolume { get; }
        ReadOnlyReactiveProperty<float> EffectsVolume { get; }
        ReadOnlyReactiveProperty<bool> Vibration { get; }
        ReadOnlyReactiveProperty<bool> PerformanceMode { get; }
    }
}
