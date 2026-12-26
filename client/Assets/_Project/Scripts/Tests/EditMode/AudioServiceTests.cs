using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Audio;
using NUnit.Framework;
using UnityEngine;
using Logger = UnityEngine.Logger;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class AudioServiceTests
    {
        private const float MinInterval = 0.5f;

        private FakeSettings _settings;
        private FakeClipLoader _loader;
        private FakeAudioClock _clock;
        private FakeMusicPlayer _music;
        private FakeRandom _random;
        private ScopeLifetime _lifetime;
        private RecordingLogHandler _log;
        private GameObject _parent;
        private SoundCatalog _catalog;
        private AudioService _audio;

        [SetUp]
        public void SetUp()
        {
            _settings = new FakeSettings();
            _loader = new FakeClipLoader();
            _clock = new FakeAudioClock { Now = 100d };
            _music = new FakeMusicPlayer();
            _random = new FakeRandom();
            _lifetime = new ScopeLifetime();
            _log = new RecordingLogHandler();
            _parent = new GameObject("Root");
            _catalog = SoundCatalog.Create(
                new SoundEntry(SoundId.Click, SoundGroup.Ui, MinInterval,
                    new SoundVariant(_loader.Add("click_a", 0.1f), 0.5f, 1.2f),
                    new SoundVariant(_loader.Add("click_b", 0.1f), 0.8f, 0.9f)),
                new SoundEntry(SoundId.WindowOpen, SoundGroup.Ui, 0f, new SoundVariant(_loader.Add("open", 0.5f))),
                new SoundEntry(SoundId.Tab, SoundGroup.Gameplay, 0f, new SoundVariant(_loader.Add("deal", 0.2f))),
                new SoundEntry(SoundId.MatchWon, SoundGroup.Gameplay, 0f, true, new SoundVariant(_loader.Add("win", 1.5f), 1f, 0.5f)));
            _audio = Create(_catalog);
            _audio.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _audio.Dispose();
            _lifetime.Dispose();
            if (_parent)
            {
                Object.DestroyImmediate(_parent);
            }

            Object.DestroyImmediate(_catalog);
            _loader.DestroyClips();
        }

        [Test]
        public void LoadingAGroup_LoadsOnlyItsSounds()
        {
            Load(SoundGroup.Ui);

            Assert.That(_loader.Loads, Is.EqualTo(new[] { "click_a", "click_b", "open" }));
        }

        [Test]
        public void Play_UsesTheChosenVariantWithItsVolumeAndPitch()
        {
            Load(SoundGroup.Ui);
            _random.Value = 1;

            _audio.Play(SoundId.Click);

            var voice = Voices().Single(source => source.clip);
            Assert.That(voice.clip, Is.SameAs(_loader.ClipAt("click_b")));
            Assert.That(voice.pitch, Is.EqualTo(0.9f));
            Assert.That(voice.volume, Is.EqualTo(0.8f * 0.7f).Within(0.0001f));
            Assert.That(_random.Ranges, Is.EqualTo(new[] { 2 }));

            _settings.Effects.Value = 0.4f;
            Assert.That(voice.volume, Is.EqualTo(0.8f * 0.4f).Within(0.0001f));
        }

        [Test]
        public void Play_SkipsARepeatWithinTheMinimumInterval()
        {
            Load(SoundGroup.Ui);

            _audio.Play(SoundId.Click);
            _clock.Now += MinInterval / 2f;
            _audio.Play(SoundId.Click);
            Assert.That(Voices().Count(source => source.clip), Is.EqualTo(1));

            _clock.Now += MinInterval;
            _audio.Play(SoundId.Click);
            Assert.That(Voices().Count(source => source.clip), Is.EqualTo(2));
        }

        [Test]
        public void Play_AfterTheClockWentBack_IsNotHeldByTheInterval()
        {
            Load(SoundGroup.Ui);
            _audio.Play(SoundId.Click);

            _clock.Now = 0.01;
            _audio.Play(SoundId.Click);

            Assert.That(Voices().Count(source => source.clip), Is.EqualTo(2));
        }

        [Test]
        public void SoundThatDucksTheMusic_DucksItForAsLongAsItPlays()
        {
            Load(SoundGroup.Gameplay);

            _audio.Play(SoundId.Tab);
            Assert.That(_music.Ducks, Is.Empty);

            _audio.Play(SoundId.MatchWon);
            Assert.That(_music.Ducks, Is.EqualTo(new[] { 3f }).Within(0.001f));
        }

        [Test]
        public void MutedEffects_LeaveTheMusicAlone()
        {
            Load(SoundGroup.Gameplay);
            _settings.Effects.Value = 0f;

            _audio.Play(SoundId.MatchWon);

            Assert.That(_music.Ducks, Is.Empty);
        }

        [Test]
        public void Play_RotatesThroughTheVoices()
        {
            Load(SoundGroup.Ui);

            for (var i = 0; i <= AudioService.VoiceCount; i++)
            {
                _audio.Play(SoundId.WindowOpen);
            }

            Assert.That(Voices(), Has.Length.EqualTo(AudioService.VoiceCount));
            Assert.That(Voices().All(source => source.clip == _loader.ClipAt("open")), Is.True);
        }

        [Test]
        public void SoundThatIsNotLoaded_IsLoggedAndNotPlayed()
        {
            Load(SoundGroup.Ui);

            _audio.Play(SoundId.Tab);
            _audio.Play(SoundId.None);

            Assert.That(Voices().Where(source => source.clip), Is.Empty);
            Assert.That(_log.Messages, Has.Count.EqualTo(1));
            Assert.That(_log.Messages[0], Does.Contain($"{SoundId.Tab} is not loaded."));
        }

        [Test]
        public void DisposingTheGroup_ReleasesItsClipsAndUnloadsIt()
        {
            var loaded = Load(SoundGroup.Ui);
            Load(SoundGroup.Gameplay);

            loaded.Dispose();
            _audio.Play(SoundId.Click);

            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "click_a", "click_b", "open" }));
            Assert.That(_log.Messages, Has.Some.Contains($"{SoundId.Click} is not loaded."));

            _audio.Play(SoundId.Tab);
            Assert.That(Voices().Single(source => source.clip).clip, Is.SameAs(_loader.ClipAt("deal")));
        }

        [Test]
        public void FailedLoad_ReleasesWhatItLoadedAndLeavesTheGroupUnloaded()
        {
            using var catalog = new CatalogScope(SoundCatalog.Create(
                new SoundEntry(SoundId.Click, SoundGroup.Ui, 0f,
                    new SoundVariant(_loader.Add("good", 0.1f)),
                    new SoundVariant(new UnityEngine.AddressableAssets.AssetReferenceT<AudioClip>("missing")))));
            var audio = Create(catalog.Value);

            Assert.That(() => audio.LoadAsync(SoundGroup.Ui, CancellationToken.None).GetAwaiter().GetResult(), Throws.InvalidOperationException);

            audio.Play(SoundId.Click);
            Assert.That(_loader.Released, Is.EqualTo(new[] { "good" }));
            Assert.That(_log.Messages, Has.Some.Contains($"{SoundId.Click} is not loaded."));
            audio.Dispose();
        }

        [Test]
        public void LoadingAGroupTwice_Fails()
        {
            Load(SoundGroup.Ui);

            Assert.That(() => Load(SoundGroup.Ui), Throws.InvalidOperationException);
        }

        [Test]
        public void SameSoundTwiceInTheCatalog_FailsOnConstruction()
        {
            using var catalog = new CatalogScope(SoundCatalog.Create(
                new SoundEntry(SoundId.Click, SoundGroup.Ui, 0f),
                new SoundEntry(SoundId.Click, SoundGroup.Gameplay, 0f)));

            Assert.That(() => Create(catalog.Value), Throws.InvalidOperationException.With.Message.Contains(nameof(SoundId.Click)));
        }

        [Test]
        public void Dispose_ReleasesEveryLoadedClip()
        {
            Load(SoundGroup.Ui);
            Load(SoundGroup.Gameplay);

            _audio.Dispose();

            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "click_a", "click_b", "open", "deal", "win" }));
        }

        [Test]
        public void UiSoundsStep_KeepsTheUiGroupLoadedUntilDisposed()
        {
            var step = new UiSoundsStep(_audio, new Logger(_log));

            step.Run(CancellationToken.None).GetAwaiter().GetResult();
            _audio.Play(SoundId.Click);
            Assert.That(Voices().Count(source => source.clip), Is.EqualTo(1));

            step.Dispose();
            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "click_a", "click_b", "open" }));
        }

        [Test]
        public void UiSoundsStep_LogsAFailedLoadAndLetsTheAppStart()
        {
            using var catalog = new CatalogScope(SoundCatalog.Create(
                new SoundEntry(SoundId.Click, SoundGroup.Ui, 0f, new SoundVariant(new UnityEngine.AddressableAssets.AssetReferenceT<AudioClip>("missing")))));
            var audio = Create(catalog.Value);
            var step = new UiSoundsStep(audio, new Logger(_log));

            Assert.That(() => step.Run(CancellationToken.None).GetAwaiter().GetResult(), Throws.Nothing);

            Assert.That(_log.Messages, Has.Some.Contains("missing"));
            step.Dispose();
            audio.Dispose();
        }

        [Test]
        public void EffectsVolume_StopsFollowingWhenTheScopeEnds()
        {
            Load(SoundGroup.Ui);
            _audio.Play(SoundId.WindowOpen);
            var voice = Voices().Single(source => source.clip);
            var volume = voice.volume;

            _lifetime.Dispose();
            _settings.Effects.Value = 0.2f;

            Assert.That(voice.volume, Is.EqualTo(volume));
        }

        [Test]
        public void GroupHandle_DisposedTwiceAfterTheService_ReleasesEachClipOnce()
        {
            var loaded = Load(SoundGroup.Ui);

            _audio.Dispose();
            loaded.Dispose();
            loaded.Dispose();

            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "click_a", "click_b", "open" }));
        }

        [Test]
        public void DisposingAGroup_StopsItsSoundsThatArePlaying()
        {
            Load(SoundGroup.Ui);
            var gameplay = Load(SoundGroup.Gameplay);
            _audio.Play(SoundId.Tab);
            _audio.Play(SoundId.WindowOpen);

            gameplay.Dispose();

            Assert.That(Voices().Where(source => source.clip).Select(source => source.clip), Is.EqualTo(new[] { _loader.ClipAt("open") }));
        }

        [Test]
        public void OverlappingLoadsOfOneGroup_Fail()
        {
            _loader.Defer = true;
            var first = _audio.LoadAsync(SoundGroup.Ui, CancellationToken.None);

            Assert.That(() => Load(SoundGroup.Ui), Throws.InvalidOperationException.With.Message.Contains("already loaded"));

            _loader.Defer = false;
            _loader.CompleteDeferred();
            first.GetAwaiter().GetResult();
            _audio.Play(SoundId.WindowOpen);
            Assert.That(Voices().Count(source => source.clip), Is.EqualTo(1));
        }

        [Test]
        public void CancelledLoad_ReleasesWhatItLoaded()
        {
            using var cancellation = new CancellationTokenSource();
            _loader.Defer = true;
            var loading = _audio.LoadAsync(SoundGroup.Ui, cancellation.Token);

            cancellation.Cancel();
            _loader.CompleteDeferred();

            Assert.That(() => loading.GetAwaiter().GetResult(), Throws.InstanceOf<OperationCanceledException>());
            Assert.That(_loader.Released, Is.EqualTo(new[] { "click_a" }));
            _audio.Play(SoundId.Click);
            Assert.That(_log.Messages, Has.Some.Contains($"{SoundId.Click} is not loaded."));
        }

        private AudioService Create(SoundCatalog catalog) =>
            new(catalog, _loader, _clock, _random, _settings, _music, _lifetime, new Logger(_log), _parent.transform);

        private IDisposable Load(SoundGroup group) => _audio.LoadAsync(group, CancellationToken.None).GetAwaiter().GetResult();

        private AudioSource[] Voices() => _parent.transform.Find("Effects").GetComponents<AudioSource>();

        private readonly struct CatalogScope : IDisposable
        {
            public CatalogScope(SoundCatalog value) => Value = value;

            public SoundCatalog Value { get; }

            public void Dispose() => Object.DestroyImmediate(Value);
        }
    }
}
