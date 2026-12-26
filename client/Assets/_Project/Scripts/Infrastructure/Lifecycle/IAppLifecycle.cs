using R3;

namespace Durak.Client.Infrastructure.Lifecycle
{
    public interface IAppLifecycle
    {
        Observable<Unit> Backgrounded { get; }
        ReadOnlyReactiveProperty<bool> IsPaused { get; }
    }
}
