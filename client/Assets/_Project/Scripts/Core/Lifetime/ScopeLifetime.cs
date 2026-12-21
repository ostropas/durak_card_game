using System;
using System.Threading;
using R3;

namespace Durak.Client.Core.Lifetime
{
    public sealed class ScopeLifetime : IScopeLifetime, IDisposable
    {
        private readonly CancellationTokenSource _cancellation = new();
        private readonly CompositeDisposable _disposables = new();

        public CancellationToken Token { get; }

        public ScopeLifetime()
        {
            // Read once: the source is cancelled but never disposed, so a late reader still gets a cancelled token.
            Token = _cancellation.Token;
        }

        public void Add(IDisposable disposable) => _disposables.Add(disposable);

        public void Dispose()
        {
            try
            {
                _cancellation.Cancel();
            }
            finally
            {
                _disposables.Dispose();
            }
        }
    }
}
