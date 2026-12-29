using Durak.Client.UI.Settings;
using NUnit.Framework;
using R3;

namespace Durak.Client.Tests.EditMode
{
    public sealed class SettingsPresenterTests
    {
        private FakeSettings _settings;
        private FakeSettingsView _view;
        private FakeTexts _texts;
        private CompositeDisposable _untilClosed;

        [SetUp]
        public void SetUp()
        {
            _settings = new FakeSettings();
            _view = new FakeSettingsView();
            _texts = new FakeTexts();
            _untilClosed = new CompositeDisposable();
            new SettingsPresenter(_view, _settings, _settings, _texts, _texts).Open(_untilClosed);
        }

        [TearDown]
        public void TearDown() => _untilClosed.Dispose();

        [Test]
        public void Open_ShowsTheSettings()
        {
            Assert.That(_view.MusicView.Value, Is.EqualTo(0.3f));
            Assert.That(_view.EffectsView.Value, Is.EqualTo(0.7f));
            Assert.That(_view.VibrationView.Shown[^1].On, Is.True);
            Assert.That(_view.PerformanceView.Shown[^1].On, Is.False);
        }

        [Test]
        public void PlayerInput_ChangesTheSettingsAndTheViewFollows()
        {
            _view.MusicView.Drags.OnNext(0.55f);
            _view.EffectsView.Drags.OnNext(0.15f);
            _view.VibrationView.Taps.OnNext(false);
            _view.PerformanceView.Taps.OnNext(true);

            Assert.That(_settings.Music.Value, Is.EqualTo(0.55f));
            Assert.That(_settings.Effects.Value, Is.EqualTo(0.15f));
            Assert.That(_settings.VibrationOn.Value, Is.False);
            Assert.That(_settings.Performance.Value, Is.True);
            Assert.That(_view.MusicView.Value, Is.EqualTo(0.55f));
            Assert.That(_view.EffectsView.Value, Is.EqualTo(0.15f));
            Assert.That(_view.VibrationView.Shown[^1].On, Is.False);
            Assert.That(_view.PerformanceView.Shown[^1].On, Is.True);
        }

        [Test]
        public void Switches_AnimateUnlessPerformanceModeIsOn()
        {
            _settings.VibrationOn.Value = false;
            Assert.That(_view.VibrationView.Shown[^1], Is.EqualTo((false, true)));

            _settings.Performance.Value = true;
            _settings.VibrationOn.Value = true;

            Assert.That(_view.PerformanceView.Shown[^1], Is.EqualTo((true, false)));
            Assert.That(_view.VibrationView.Shown[^1], Is.EqualTo((true, false)));
        }

        [Test]
        public void LanguageButton_ShowsTheLanguageAndSwitchesToTheNext()
        {
            Assert.That(_view.Language, Is.EqualTo(FakeTexts.FirstLanguage));

            _view.LanguageTaps.OnNext(Unit.Default);

            Assert.That(_view.Language, Is.EqualTo(FakeTexts.NextLanguage));
        }

        [Test]
        public void ClosingTheWindow_StopsListening()
        {
            _untilClosed.Dispose();

            _view.MusicView.Drags.OnNext(0.95f);
            _view.VibrationView.Taps.OnNext(false);
            _view.LanguageTaps.OnNext(Unit.Default);
            _settings.Effects.Value = 0.05f;
            _settings.Performance.Value = true;

            Assert.That(_settings.Music.Value, Is.EqualTo(0.3f));
            Assert.That(_settings.VibrationOn.Value, Is.True);
            Assert.That(_texts.Language.CurrentValue, Is.EqualTo(FakeTexts.FirstLanguage));
            Assert.That(_view.EffectsView.Value, Is.EqualTo(0.7f));
            Assert.That(_view.PerformanceView.Shown, Has.Count.EqualTo(1));
        }
    }
}
