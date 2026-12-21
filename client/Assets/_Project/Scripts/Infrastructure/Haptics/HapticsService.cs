using Durak.Client.Infrastructure.Settings;

namespace Durak.Client.Infrastructure.Haptics
{
    public sealed class HapticsService : IHapticsService
    {
        public const int TapMilliseconds = 15;
        public const int TapAmplitude = 90;

        private readonly ISettingsModel _settings;
        private readonly IVibrator _vibrator;

        public HapticsService(ISettingsModel settings, IVibrator vibrator)
        {
            _settings = settings;
            _vibrator = vibrator;
        }

        public void Tap()
        {
            if (!_settings.Vibration.CurrentValue)
            {
                return;
            }

            _vibrator.Vibrate(TapMilliseconds, TapAmplitude);
        }
    }
}
