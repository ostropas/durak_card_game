using R3;
using UnityEngine;

namespace Durak.Client.Infrastructure.Lifecycle
{
    // A component, because Unity reports a pause only to components.
    [DisallowMultipleComponent]
    public sealed class AppLifecycle : MonoBehaviour, IAppLifecycle
    {
        private readonly ReactiveProperty<bool> _isPaused = new();

        // Android may kill a backgrounded app without quitting it, so losing focus is the last reliable moment to save.
        public Observable<Unit> Backgrounded { get; } =
            Observable.FromEvent<bool>(
                    static handler => Application.focusChanged += handler,
                    static handler => Application.focusChanged -= handler)
                .Where(static focused => !focused)
                .AsUnitObservable();

        public ReadOnlyReactiveProperty<bool> IsPaused => _isPaused;

        private void OnApplicationPause(bool paused) => _isPaused.Value = paused;

        private void OnDestroy() => _isPaused.Dispose();
    }
}
