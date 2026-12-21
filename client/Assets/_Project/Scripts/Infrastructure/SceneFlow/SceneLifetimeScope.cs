using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Scopes;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.SceneFlow
{
    public abstract class SceneLifetimeScope : LifetimeScope
    {
        [SerializeField] private MusicPlaylist _music;

        protected override void Awake()
        {
            // SceneFlow builds the scope after the scene has loaded, with Root as its parent.
            autoRun = false;
            base.Awake();
        }

        protected sealed override void Configure(IContainerBuilder builder)
        {
            builder.RegisterScopeLifetime();
            builder.Register<ScopedAssetProvider>(Lifetime.Singleton).As<IAssetProvider>();
            if (_music)
            {
                builder.RegisterSceneMusic(_music);
            }

            ConfigureScene(builder);
        }

        protected abstract void ConfigureScene(IContainerBuilder builder);
    }
}
