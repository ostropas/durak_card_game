using R3;
using UnityEngine;

namespace Durak.Client.Infrastructure.Lifecycle
{
    // Android may kill a backgrounded app without quitting it, so losing focus is the last reliable moment to save.
    public sealed class AppLifecycle : IAppLifecycle
    {
        public Observable<Unit> Backgrounded { get; } =
            Observable.FromEvent<bool>(
                    static handler => Application.focusChanged += handler,
                    static handler => Application.focusChanged -= handler)
                .Where(static focused => !focused)
                .AsUnitObservable();
    }
}
