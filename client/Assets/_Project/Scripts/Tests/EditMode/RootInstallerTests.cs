using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Firebase;
using Durak.Client.Infrastructure.Haptics;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Lifecycle;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Infrastructure.Network.Recording;
using Durak.Client.Infrastructure.Performance;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.Root;
using Durak.Client.Root.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using LitMotion;
using NUnit.Framework;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class RootInstallerTests
    {
        private GameObject _rootObject;
        private GameObject _loadingScreenObject;
        private SceneCatalog _scenes;
        private SoundCatalog _sounds;
        private ServerConfig _server;
        private string _recording;
        private bool _recordsOutsideTheTest;
        private string _playedFileOutsideTheTest;

        [SetUp]
        public void SetUp()
        {
            _recordsOutsideTheTest = EditorMatchRecordings.Records;
            _playedFileOutsideTheTest = EditorMatchRecordings.PlayedFile;
            EditorMatchRecordings.Records = false;
            EditorMatchRecordings.PlayedFile = string.Empty;
            _recording = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

            _rootObject = new GameObject("Root");
            _rootObject.SetActive(false);
            _rootObject.AddComponent<RootLifetimeScope>();

            _loadingScreenObject = new GameObject("LoadingScreen");
            _loadingScreenObject.SetActive(false);
            _loadingScreenObject.AddComponent<LoadingScreen>();

            _scenes = ScriptableObject.CreateInstance<SceneCatalog>();
            _sounds = SoundCatalog.Create();
            _server = ScriptableObject.CreateInstance<ServerConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_rootObject);
            Object.DestroyImmediate(_loadingScreenObject);
            Object.DestroyImmediate(_scenes);
            Object.DestroyImmediate(_sounds);
            Object.DestroyImmediate(_server);
            File.Delete(_recording);
            EditorMatchRecordings.Records = _recordsOutsideTheTest;
            EditorMatchRecordings.PlayedFile = _playedFileOutsideTheTest;
        }

        [Test]
        public void InstallRoot_ResolvesInitializationLogicAndItsSteps()
        {
            var builder = new ContainerBuilder();
            builder.InstallRoot(_rootObject.GetComponent<RootLifetimeScope>(), _scenes, _sounds, _server, _loadingScreenObject.GetComponent<LoadingScreen>());

            using var container = builder.Build();

            Assert.That(container.Resolve<IReadOnlyList<IAsyncStartable>>(), Has.Exactly(1).InstanceOf<InitializationLogic>());
            var steps = container.Resolve<IReadOnlyList<IInitializationStep>>();
            Assert.That(steps[0], Is.InstanceOf<FirebaseStep>(), "crash reporting has to cover every later step");
            Assert.That(steps[1], Is.SameAs(container.Resolve<IConnectionStatusModel>()), "the server can wake up while the content loads");
            Assert.That(steps.Last(), Is.InstanceOf<FirstConnectionStep>(), "its message needs the fonts and the texts");
            Assert.That(container.Resolve<IReadOnlyList<IInitializationStep>>(), Has.Exactly(1).InstanceOf<AddressablesInitializationStep>());
            Assert.That(container.Resolve<ILoadingScreen>(), Is.InstanceOf<LoadingScreen>());
            Assert.That(container.Resolve<ILoadingMessage>(), Is.SameAs(container.Resolve<ILoadingScreen>()));
            Assert.That(container.Resolve<IReadOnlyList<IInitializationStep>>(), Has.Exactly(1).InstanceOf<UiSoundsStep>());
            Assert.That(container.Resolve<IReadOnlyList<IInitializationStep>>(), Has.Exactly(1).SameAs(container.Resolve<ITexts>()));
            Assert.That(container.Resolve<ILanguageService>(), Is.SameAs(container.Resolve<ITexts>()));
            Assert.That(container.Resolve<IRealtimeClient>(), Is.SameAs(container.Resolve<IConnectionStatusModel>()));
            Assert.That(container.Resolve<IRealtimeClient>(), Is.InstanceOf<RealtimeClient>());
            Assert.That(container.Resolve<IApiClient>(), Is.InstanceOf<ApiClient>());
            Assert.That(container.Resolve<ISceneNavigation>(), Is.SameAs(container.Resolve<SceneNavigation>()));
            Assert.That(container.Resolve<IProfileModel>(), Is.SameAs(container.Resolve<ProfileModel>()));
            Assert.That(container.Resolve<IWalletModel>(), Is.SameAs(container.Resolve<WalletModel>()));
            Assert.That(container.Resolve<ISettingsModel>(), Is.InstanceOf<SettingsService>());
            Assert.That(container.Resolve<ISettingsService>(), Is.SameAs(container.Resolve<ISettingsModel>()));
            var initializables = container.Resolve<IReadOnlyList<IInitializable>>();
            Assert.That(initializables, Has.Exactly(1).InstanceOf<FrameRatePolicy>());
            Assert.That(initializables, Has.Exactly(1).InstanceOf<ProfileSync>());
            Assert.That(container.Resolve<SignedInPlayer>(), Is.SameAs(initializables.OfType<SignedInPlayer>().Single()));
            Assert.That(container.Resolve<TableCatalog>(), Is.SameAs(initializables.OfType<TableCatalog>().Single()));
            Assert.That(container.Resolve<IProfileStore>(), Is.InstanceOf<JsonProfileStore>());
            Assert.That(container.Resolve<IGuestAccount>(), Is.SameAs(container.Resolve<IIdTokenSource>()));
            Assert.That(container.Resolve<CheatService>().State.CurrentValue, Is.EqualTo(CheatState.Ready));
            Assert.That(container.Resolve<InterruptedMatch>(), Is.SameAs(initializables.OfType<InterruptedMatch>().Single()));
            Assert.That(initializables, Has.None.InstanceOf<MatchRecorder>());
            Assert.That(initializables, Has.Exactly(1).InstanceOf<AudioService>());
            Assert.That(container.Resolve<IAudioService>(), Is.SameAs(initializables.OfType<AudioService>().Single()));
            Assert.That(container.Resolve<ISoundBank>(), Is.SameAs(container.Resolve<IAudioService>()));
            Assert.That(container.Resolve<SoundCatalog>(), Is.SameAs(_sounds));
            Assert.That(container.Resolve<IRandom>(), Is.InstanceOf<SystemRandom>());
            Assert.That(initializables, Has.Exactly(1).InstanceOf<MusicPlayer>());
            Assert.That(container.Resolve<IMusicPlayer>(), Is.SameAs(initializables.OfType<MusicPlayer>().Single()));
            Assert.That(container.Resolve<IAudioClipLoader>(), Is.InstanceOf<AddressablesAudioClipLoader>());
            Assert.That(container.Resolve<IAudioClock>(), Is.InstanceOf<DspAudioClock>());
            Assert.That(container.Resolve<IHapticsService>(), Is.InstanceOf<HapticsService>());
            Assert.That(container.Resolve<IBackButton>(), Is.InstanceOf<BackButton>());
            Assert.That(container.Resolve<IAppLifecycle>(), Is.InstanceOf<AppLifecycle>());
            Assert.That(container.Resolve<IMotionScheduler>(), Is.SameAs(MotionScheduler.UpdateIgnoreTimeScale));
        }

        [Test]
        public void InstallRoot_WhileMatchesAreRecorded_AddsTheRecorderToTheLiveClient()
        {
            EditorMatchRecordings.Records = true;
            var builder = new ContainerBuilder();
            builder.InstallRoot(_rootObject.GetComponent<RootLifetimeScope>(), _scenes, _sounds, _server, _loadingScreenObject.GetComponent<LoadingScreen>());

            using var container = builder.Build();

            Assert.That(container.Resolve<IReadOnlyList<IInitializable>>(), Has.Exactly(1).InstanceOf<MatchRecorder>());
            Assert.That(container.Resolve<IRealtimeClient>(), Is.InstanceOf<RealtimeClient>());
        }

        [Test]
        public void InstallRoot_WithARecordedMatchToPlay_PutsItInPlaceOfTheLiveClient()
        {
            File.WriteAllBytes(_recording, Array.Empty<byte>());
            EditorMatchRecordings.PlayedFile = _recording;
            var builder = new ContainerBuilder();
            builder.InstallRoot(_rootObject.GetComponent<RootLifetimeScope>(), _scenes, _sounds, _server, _loadingScreenObject.GetComponent<LoadingScreen>());

            using var container = builder.Build();

            Assert.That(container.Resolve<IRealtimeClient>(), Is.InstanceOf<RecordedMatchClient>());
            Assert.That(container.Resolve<IConnectionStatusModel>(), Is.SameAs(container.Resolve<IRealtimeClient>()));
            Assert.That(container.Resolve<IApiClient>(), Is.SameAs(container.Resolve<IRealtimeClient>()));
            Assert.That(container.Resolve<IReadOnlyList<IInitializationStep>>(), Has.Exactly(1).SameAs(container.Resolve<IRealtimeClient>()));
        }
    }
}
