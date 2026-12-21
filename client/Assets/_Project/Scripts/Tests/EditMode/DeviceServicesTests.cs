using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Audio;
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
        public void Audio_SourcesFollowTheVolumesUntilTheScopeEnds()
        {
            var parent = new GameObject("Root");
            try
            {
                new AudioService(_settings, _lifetime, parent.transform).Initialize();
                var sources = parent.GetComponentsInChildren<AudioSource>();
                var music = System.Array.Find(sources, source => source.loop);
                var effects = System.Array.Find(sources, source => !source.loop);
                Assert.That(music.volume, Is.EqualTo(0.3f));
                Assert.That(effects.volume, Is.EqualTo(0.7f));

                _settings.Music.Value = 0.9f;
                _settings.Effects.Value = 0.1f;
                Assert.That(music.volume, Is.EqualTo(0.9f));
                Assert.That(effects.volume, Is.EqualTo(0.1f));

                _lifetime.Dispose();
                _settings.Music.Value = 0.2f;
                Assert.That(music.volume, Is.EqualTo(0.9f));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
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
