using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Navigation;
using Durak.Contracts;
using NUnit.Framework;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class InterruptedMatchTests
    {
        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");
        private static readonly Guid Match = new("0a1b2c3d-0000-0000-0000-000000000002");
        private static readonly Guid OtherMatch = new("0a1b2c3d-0000-0000-0000-000000000003");

        private FakeRealtimeClient _client;
        private ScopeLifetime _lifetime;
        private InterruptedMatch _interrupted;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _lifetime = new ScopeLifetime();
            _interrupted = new InterruptedMatch(_client, _lifetime);
            _interrupted.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _interrupted.Dispose();
        }

        [Test]
        public void FirstWelcome_NamesTheMatchLeftRunning()
        {
            Assert.That(_interrupted.Id.CurrentValue, Is.Null);

            Welcome(Match);

            Assert.That(_interrupted.Id.CurrentValue, Is.EqualTo(Match));
        }

        [Test]
        public void TutorialLeftRunning_IsNotReturnedTo()
        {
            _client.Receive(MessageType.Welcome, new Welcome(Player, Match, IsNewcomer: true, IsTutorialActive: true));

            Assert.That(_interrupted.Id.CurrentValue, Is.Null);
        }

        [Test]
        public void MatchNamedByALaterWelcome_IsNotAnInterruptedOne()
        {
            Welcome(null);
            Welcome(Match);

            Assert.That(_interrupted.Id.CurrentValue, Is.Null);
        }

        [Test]
        public void MatchStillRunningAtTheNextConnect_StaysInterrupted()
        {
            Welcome(Match);

            Welcome(Match);

            Assert.That(_interrupted.Id.CurrentValue, Is.EqualTo(Match));
        }

        [Test]
        public void MatchGoneAtTheNextConnect_IsForgotten([Values] bool anotherRuns)
        {
            Welcome(Match);

            Welcome(anotherRuns ? OtherMatch : null);

            Assert.That(_interrupted.Id.CurrentValue, Is.Null);
        }

        [Test]
        public void MatchThatEnds_IsForgotten()
        {
            Welcome(Match);

            Update(MatchPhase.Attack);
            Assert.That(_interrupted.Id.CurrentValue, Is.EqualTo(Match));
            Update(MatchPhase.Finished);

            Assert.That(_interrupted.Id.CurrentValue, Is.Null);
        }

        [Test]
        public void Settle_AfterTheAppIsGone_IsQuiet()
        {
            Welcome(Match);
            _interrupted.Dispose();

            Assert.DoesNotThrow(() => _interrupted.Settle());
        }

        [Test]
        public void SettledMatch_IsNotNamedAgain()
        {
            Welcome(Match);

            _interrupted.Settle();
            Welcome(Match);

            Assert.That(_interrupted.Id.CurrentValue, Is.Null);
        }

        private void Welcome(Guid? activeMatch) => _client.Receive(MessageType.Welcome, new Welcome(Player, activeMatch));

        private void Update(MatchPhase phase) =>
            _client.Receive(
                MessageType.MatchUpdate,
                new MatchUpdate(4, Array.Empty<MatchEvent>(), View(phase: phase), Array.Empty<MatchAction>()));
    }
}
