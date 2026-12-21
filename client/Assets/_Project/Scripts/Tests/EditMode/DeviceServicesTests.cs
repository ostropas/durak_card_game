using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Haptics;
using Durak.Client.Infrastructure.Performance;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class DeviceServicesTests
    {
        private FakeSettings _settings;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _settings = new FakeSettings();
            _lifetime = new ScopeLifetime();
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [Test]
        public void Haptics_TapVibratesOnlyWhileVibrationIsOn()
        {
            var vibrator = new FakeVibrator();
            var haptics = new HapticsService(_settings, vibrator);

            haptics.Tap();
            _settings.VibrationOn.Value = false;
            haptics.Tap();

            Assert.That(vibrator.Pulses, Is.EqualTo(new[] { (HapticsService.TapMilliseconds, HapticsService.TapAmplitude) }));
        }

        [Test]
        public void FrameRate_DropsInPerformanceMode()
        {
            var previous = Application.targetFrameRate;
            try
            {
                new FrameRatePolicy(_settings, _lifetime).Initialize();
                Assert.That(Application.targetFrameRate, Is.EqualTo(FrameRatePolicy.DefaultFrameRate));

                _settings.Performance.Value = true;

                Assert.That(Application.targetFrameRate, Is.EqualTo(FrameRatePolicy.PerformanceModeFrameRate));
            }
            finally
            {
                Application.targetFrameRate = previous;
            }
        }
    }
}
