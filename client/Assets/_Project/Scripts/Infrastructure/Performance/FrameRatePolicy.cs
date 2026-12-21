using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Settings;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.Performance
{
    public sealed class FrameRatePolicy : IInitializable
    {
        public const int DefaultFrameRate = 60;
        public const int PerformanceModeFrameRate = 30;

        private readonly ISettingsModel _settings;
        private readonly IScopeLifetime _lifetime;

        public FrameRatePolicy(ISettingsModel settings, IScopeLifetime lifetime)
        {
            _settings = settings;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _settings.PerformanceMode
                .Subscribe(static on => Application.targetFrameRate = on ? PerformanceModeFrameRate : DefaultFrameRate)
                .AddTo(_lifetime);
    }
}
