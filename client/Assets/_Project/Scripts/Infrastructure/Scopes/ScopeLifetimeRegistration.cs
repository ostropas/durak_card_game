using Durak.Client.Core.Lifetime;
using VContainer;

namespace Durak.Client.Infrastructure.Scopes
{
    public static class ScopeLifetimeRegistration
    {
        public static void RegisterScopeLifetime(this IContainerBuilder builder) =>
            builder.Register<ScopeLifetime>(Lifetime.Singleton).As<IScopeLifetime>();
    }
}
