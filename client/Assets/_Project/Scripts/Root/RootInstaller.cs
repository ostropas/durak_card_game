using System.IO;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Firebase;
using Durak.Client.Infrastructure.Haptics;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Lifecycle;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Infrastructure.Performance;
using Durak.Client.Infrastructure.Scopes;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.Infrastructure.Text;
using Durak.Client.Root.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.Root.Tutorial;
using LitMotion;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Root
{
    public static class RootInstaller
    {
        public static void InstallRoot(
            this IContainerBuilder builder,
            LifetimeScope root,
            SceneCatalog scenes,
            SoundCatalog sounds,
            ServerConfig server,
            LoadingScreen loadingScreen)
        {
            builder.RegisterInstance(Debug.unityLogger).As<ILogger>();
            builder.RegisterInstance(UnityFrameProvider.Update);
            builder.RegisterInstance(MotionScheduler.UpdateIgnoreTimeScale);
            // Not UpdateRealtime: in R3 1.3.1 its timers fire on their first frame.
            builder.RegisterInstance(UnityTimeProvider.UpdateIgnoreTimeScale);
            builder.RegisterComponentOnNewGameObject<AppLifecycle>(Lifetime.Singleton)
                .UnderTransform(root.transform)
                .As<IAppLifecycle>();
            builder.RegisterScopeLifetime();

            builder.RegisterComponentInNewPrefab(loadingScreen, Lifetime.Singleton)
                .UnderTransform(root.transform)
                .As<ILoadingScreen, ILoadingMessage>();

            builder.RegisterInstance(scenes);
            builder.Register<SceneFlow>(Lifetime.Singleton)
                .As<ISceneFlow>()
                .WithParameter<LifetimeScope>(root);
            builder.Register<SceneNavigation>(Lifetime.Singleton).AsSelf().As<ISceneNavigation>();
            builder.RegisterEntryPoint<InterruptedMatch>().AsSelf();
            builder.RegisterEntryPoint<TutorialModel>().AsSelf();

            builder.Register<FirebaseStep>(Lifetime.Singleton).As<IInitializationStep>();
            builder.RegisterServerClients();
            builder.Register<AddressablesInitializationStep>(Lifetime.Singleton).As<IInitializationStep>();
            builder.Register<TextMeshProAssetsStep>(Lifetime.Singleton).As<IInitializationStep>();
            builder.Register<LocalizedTexts>(Lifetime.Singleton).As<IInitializationStep, ITexts, ILanguageService>();
            builder.Register<UiSoundsStep>(Lifetime.Singleton).As<IInitializationStep>();
            builder.Register<FirstConnectionStep>(Lifetime.Singleton).As<IInitializationStep>();

            builder.Register<ProfileModel>(Lifetime.Singleton).AsSelf().As<IProfileModel>();
            builder.Register<WalletModel>(Lifetime.Singleton).AsSelf().As<IWalletModel>();
            builder.Register<JsonProfileStore>(Lifetime.Singleton)
                .As<IProfileStore>()
                .WithParameter(Path.Combine(Application.persistentDataPath, "profile.json"));
            builder.RegisterEntryPoint<ProfileSync>();
            builder.RegisterEntryPoint<SignedInPlayer>().AsSelf();
            builder.Register<CheatService>(Lifetime.Singleton);

            builder.RegisterInstance(server);
            builder.Register<FirebaseIdTokenSource>(Lifetime.Singleton).As<IIdTokenSource, IGuestAccount>();
            builder.Register<WebSocketTransport>(Lifetime.Singleton).As<IRealtimeTransport>();
            builder.Register<Retries>(Lifetime.Singleton);
            builder.RegisterEntryPoint<TableCatalog>().AsSelf();

            builder.Register<PlayerPrefsSettingsStore>(Lifetime.Singleton).As<ISettingsStore>();
            builder.Register<SettingsService>(Lifetime.Singleton).As<ISettingsModel, ISettingsService>();
            builder.RegisterEntryPoint<FrameRatePolicy>();
            builder.RegisterInstance(sounds);
            builder.Register<SystemRandom>(Lifetime.Singleton).As<IRandom>();
            builder.Register<AddressablesAudioClipLoader>(Lifetime.Singleton).As<IAudioClipLoader>();
            builder.Register<DspAudioClock>(Lifetime.Singleton).As<IAudioClock>();
            builder.RegisterEntryPoint<AudioService>().WithParameter(root.transform);
            builder.RegisterEntryPoint<MusicPlayer>().WithParameter(root.transform);
#if UNITY_ANDROID && !UNITY_EDITOR
            builder.Register<AndroidVibrator>(Lifetime.Singleton).As<IVibrator>();
#else
            builder.Register<SilentVibrator>(Lifetime.Singleton).As<IVibrator>();
#endif
            builder.Register<HapticsService>(Lifetime.Singleton).As<IHapticsService>();
            builder.Register<BackButton>(Lifetime.Singleton).As<IBackButton>();

            builder.RegisterEntryPoint<InitializationLogic>();
        }
    }
}
