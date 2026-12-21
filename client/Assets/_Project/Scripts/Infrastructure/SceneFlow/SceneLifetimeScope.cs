using VContainer.Unity;

namespace Durak.Client.Infrastructure.SceneFlow
{
    public abstract class SceneLifetimeScope : LifetimeScope
    {
        protected override void Awake()
        {
            // SceneFlow builds the scope after the scene has loaded, with Root as its parent.
            autoRun = false;
            base.Awake();
        }
    }
}
