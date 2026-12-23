using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Infrastructure.SceneFlow;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Root
{
    public sealed class RootLifetimeScope : LifetimeScope
    {
        [SerializeField] private SceneCatalog _scenes;
        [SerializeField] private SoundCatalog _sounds;
        [SerializeField] private ServerConfig _server;
        [SerializeField] private LoadingScreen _loadingScreen;

        protected override void Configure(IContainerBuilder builder) =>
            builder.InstallRoot(this, _scenes, _sounds, _server, _loadingScreen);
    }
}
