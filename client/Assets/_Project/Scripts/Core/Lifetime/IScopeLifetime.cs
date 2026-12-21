using System;
using System.Threading;

namespace Durak.Client.Core.Lifetime
{
    public interface IScopeLifetime
    {
        CancellationToken Token { get; }
        void Add(IDisposable disposable);
    }
}
