namespace Durak.Client.Infrastructure.Settings
{
    public sealed class GameSettings
    {
        public GameSettings(float musicVolume, float effectsVolume, bool vibration, bool performanceMode)
        {
            MusicVolume = musicVolume;
            EffectsVolume = effectsVolume;
            Vibration = vibration;
            PerformanceMode = performanceMode;
        }

        public static GameSettings Default => new(0.6f, 0.8f, true, false);

        public float MusicVolume { get; }
        public float EffectsVolume { get; }
        public bool Vibration { get; }
        public bool PerformanceMode { get; }
    }
}
