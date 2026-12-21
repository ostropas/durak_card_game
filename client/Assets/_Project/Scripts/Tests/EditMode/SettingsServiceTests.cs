using Durak.Client.Infrastructure.Settings;
using NUnit.Framework;
using R3;

namespace Durak.Client.Tests.EditMode
{
    public sealed class SettingsServiceTests
    {
        private FakeFrameProvider _frames;
        private FakeAppLifecycle _lifecycle;
        private FakeSettingsStore _store;

        [SetUp]
        public void SetUp()
        {
            _frames = new FakeFrameProvider();
            _lifecycle = new FakeAppLifecycle();
            _store = new FakeSettingsStore(new GameSettings(0.25f, 0.5f, false, true));
        }

        [Test]
        public void ExposesTheStoredSettings()
        {
            using var service = new SettingsService(_store, _lifecycle, _frames);

            Assert.That(service.MusicVolume.CurrentValue, Is.EqualTo(0.25f));
            Assert.That(service.EffectsVolume.CurrentValue, Is.EqualTo(0.5f));
            Assert.That(service.Vibration.CurrentValue, Is.False);
            Assert.That(service.PerformanceMode.CurrentValue, Is.True);
        }

        [Test]
        public void KeepsVolumesBetweenZeroAndOne()
        {
            _store = new FakeSettingsStore(new GameSettings(1.5f, -0.2f, false, true));
            using var service = new SettingsService(_store, _lifecycle, _frames);
            Assert.That(service.MusicVolume.CurrentValue, Is.EqualTo(1f));
            Assert.That(service.EffectsVolume.CurrentValue, Is.EqualTo(0f));

            service.SetMusicVolume(-3f);
            service.SetEffectsVolume(7f);

            Assert.That(service.MusicVolume.CurrentValue, Is.EqualTo(0f));
            Assert.That(service.EffectsVolume.CurrentValue, Is.EqualTo(1f));
        }

        [Test]
        public void SavesOnceTheChangesSettle()
        {
            using var service = new SettingsService(_store, _lifecycle, _frames);

            service.SetMusicVolume(0.4f);
            _frames.Advance(SettingsService.SettleFrames - 1);
            service.SetMusicVolume(0.45f);
            service.SetVibration(true);
            _frames.Advance(SettingsService.SettleFrames - 1);
            Assert.That(_store.Saved, Is.Empty);
            _frames.Advance(1);

            Assert.That(_store.Saved, Has.Count.EqualTo(1));
            var saved = _store.Saved[0];
            Assert.That(saved.MusicVolume, Is.EqualTo(0.45f));
            Assert.That(saved.EffectsVolume, Is.EqualTo(0.5f));
            Assert.That(saved.Vibration, Is.True);
            Assert.That(saved.PerformanceMode, Is.True);
        }

        [Test]
        public void Dispose_SavesChangesThatHaveNotSettledYet()
        {
            var service = new SettingsService(_store, _lifecycle, _frames);
            service.SetEffectsVolume(0.9f);

            service.Dispose();

            Assert.That(_store.Saved, Has.Count.EqualTo(1));
            Assert.That(_store.Saved[0].EffectsVolume, Is.EqualTo(0.9f));
        }

        [Test]
        public void Dispose_SavesNothingWhenNothingChanged()
        {
            var service = new SettingsService(_store, _lifecycle, _frames);
            service.SetPerformanceMode(true);

            service.Dispose();
            _frames.Advance(SettingsService.SettleFrames);

            Assert.That(_store.Saved, Is.Empty);
        }

        [Test]
        public void GoingToTheBackground_SavesUnsavedChangesAtOnce()
        {
            using var service = new SettingsService(_store, _lifecycle, _frames);
            _lifecycle.Background.OnNext(Unit.Default);
            Assert.That(_store.Saved, Is.Empty, "nothing changed yet");

            service.SetMusicVolume(0.65f);
            _lifecycle.Background.OnNext(Unit.Default);

            Assert.That(_store.Saved, Has.Count.EqualTo(1), "saved without waiting for the values to settle");
            Assert.That(_store.Saved[0].MusicVolume, Is.EqualTo(0.65f));
            _frames.Advance(SettingsService.SettleFrames);
            Assert.That(_store.Saved, Has.Count.EqualTo(1), "nothing is left to save once the values settle");
        }
    }
}
