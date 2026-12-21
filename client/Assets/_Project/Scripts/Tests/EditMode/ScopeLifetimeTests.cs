using System;
using Durak.Client.Core.Lifetime;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ScopeLifetimeTests
    {
        private sealed class FlagDisposable : IDisposable
        {
            public bool IsDisposed { get; private set; }

            public void Dispose() => IsDisposed = true;
        }

        [Test]
        public void Dispose_CancelsToken()
        {
            var lifetime = new ScopeLifetime();
            Assert.That(lifetime.Token.IsCancellationRequested, Is.False);

            lifetime.Dispose();

            Assert.That(lifetime.Token.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Dispose_DisposesWhatWasAdded()
        {
            var lifetime = new ScopeLifetime();
            var subscription = new FlagDisposable().AddTo(lifetime);

            lifetime.Dispose();

            Assert.That(subscription.IsDisposed, Is.True);
        }

        [Test]
        public void Dispose_WhenATokenCallbackThrows_StillDisposesWhatWasAdded()
        {
            var lifetime = new ScopeLifetime();
            lifetime.Token.Register(() => throw new InvalidOperationException("callback failed"));
            var subscription = new FlagDisposable().AddTo(lifetime);

            Assert.Throws<AggregateException>(lifetime.Dispose);

            Assert.That(subscription.IsDisposed, Is.True);
        }

        [Test]
        public void Add_AfterDispose_DisposesAtOnce()
        {
            var lifetime = new ScopeLifetime();
            lifetime.Dispose();

            var subscription = new FlagDisposable().AddTo(lifetime);

            Assert.That(subscription.IsDisposed, Is.True);
        }

        [Test]
        public void AddTo_ReturnsTheSameDisposable()
        {
            using var lifetime = new ScopeLifetime();
            var subscription = new FlagDisposable();

            Assert.That(subscription.AddTo(lifetime), Is.SameAs(subscription));
        }
    }
}
