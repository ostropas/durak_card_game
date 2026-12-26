using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class RunningMatchReturnTests
    {
        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");
        private static readonly Guid Match = new("0a1b2c3d-0000-0000-0000-000000000002");

        private FakeRealtimeClient _client;
        private FakeSceneNavigation _navigation;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _navigation = new FakeSceneNavigation();
            _lifetime = new ScopeLifetime();
            new RunningMatchReturn(_client, _navigation, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [Test]
        public void FirstWelcome_WithARunningMatch_OpensTheTableOnce()
        {
            Welcome(Match);
            Welcome(Match);

            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "Gameplay" }));
        }

        [Test]
        public void MatchNamedByALaterWelcome_IsNotOpened()
        {
            Welcome(null);
            Welcome(Match);

            Assert.That(_navigation.Opened, Is.Empty);
        }

        private void Welcome(Guid? activeMatch) => _client.Receive(MessageType.Welcome, new Welcome(Player, activeMatch));
    }
}
