using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Scopes;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.Infrastructure.Text;
using Durak.Client.Root.Player;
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
            LoadingScreen loadingScreen)
        {
            builder.RegisterInstance(Debug.unityLogger).As<ILogger>();
            builder.RegisterScopeLifetime();

            builder.RegisterComponentInNewPrefab(loadingScreen, Lifetime.Singleton)
                .UnderTransform(root.transform)
                .As<ILoadingScreen>();

            builder.RegisterInstance(scenes);
            builder.Register<SceneFlow>(Lifetime.Singleton)
                .As<ISceneFlow>()
                .WithParameter<LifetimeScope>(root);

            builder.Register<AddressablesInitializationStep>(Lifetime.Singleton).As<IInitializationStep>();
            builder.Register<TextMeshProAssetsStep>(Lifetime.Singleton).As<IInitializationStep>();

            builder.Register<ProfileModel>(Lifetime.Singleton).AsSelf().As<IProfileModel>();
            builder.Register<WalletModel>(Lifetime.Singleton).AsSelf().As<IWalletModel>();
            builder.Register<GuestProfileStep>(Lifetime.Singleton).As<IInitializationStep>();

            builder.RegisterEntryPoint<InitializationLogic>();
        }
    }
}
