using UnityEngine;

namespace Durak.Client.Infrastructure.Settings
{
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        private const string MusicVolumeKey = "settings.music_volume";
        private const string EffectsVolumeKey = "settings.effects_volume";
        private const string VibrationKey = "settings.vibration";
        private const string PerformanceModeKey = "settings.performance_mode";

        public GameSettings Load()
        {
            var defaults = GameSettings.Default;
            return new GameSettings(
                PlayerPrefs.GetFloat(MusicVolumeKey, defaults.MusicVolume),
                PlayerPrefs.GetFloat(EffectsVolumeKey, defaults.EffectsVolume),
                PlayerPrefs.GetInt(VibrationKey, ToInt(defaults.Vibration)) != 0,
                PlayerPrefs.GetInt(PerformanceModeKey, ToInt(defaults.PerformanceMode)) != 0);
        }

        public void Save(GameSettings settings)
        {
            PlayerPrefs.SetFloat(MusicVolumeKey, settings.MusicVolume);
            PlayerPrefs.SetFloat(EffectsVolumeKey, settings.EffectsVolume);
            PlayerPrefs.SetInt(VibrationKey, ToInt(settings.Vibration));
            PlayerPrefs.SetInt(PerformanceModeKey, ToInt(settings.PerformanceMode));
            PlayerPrefs.Save();
        }

        private static int ToInt(bool value) => value ? 1 : 0;
    }
}
