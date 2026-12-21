using System;

namespace Durak.Client.Core.Lifetime
{
    public static class ScopeLifetimeExtensions
    {
        public static T AddTo<T>(this T disposable, IScopeLifetime lifetime) where T : IDisposable
        {
            lifetime.Add(disposable);
            return disposable;
        }
    }
}
