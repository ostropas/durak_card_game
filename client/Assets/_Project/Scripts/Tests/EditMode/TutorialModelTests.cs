using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TutorialModelTests
    {
        private static readonly Guid Match = new("0a1b2c3d-0000-0000-0000-000000000002");

        private FakeRealtimeClient _client;
        private ScopeLifetime _lifetime;
        private TutorialModel _tutorial;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _lifetime = new ScopeLifetime();
            _tutorial = new TutorialModel(_client, _lifetime);
            _tutorial.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _tutorial.Dispose();
        }

        [TestCase(true, false, false, true)]
        [TestCase(false, false, false, false)]
        [TestCase(true, true, false, false)]
        [TestCase(true, true, true, true)]
        public void Newcomer_IsOfferedTheTutorialUnlessAnotherMatchRuns(bool isNewcomer, bool isInMatch, bool isTutorial, bool expected)
        {
            Welcome(isNewcomer, isInMatch ? Match : null, isTutorial);

            Assert.That(_tutorial.IsOffered.CurrentValue, Is.EqualTo(expected));
        }

        [Test]
        public void SkippedTutorial_IsNotOfferedAgainAfterAReconnect()
        {
            Welcome(isNewcomer: true);

            _tutorial.SkipUntilNextLaunch();
            Assert.That(_tutorial.IsOffered.CurrentValue, Is.False);
            Welcome(isNewcomer: true);

            Assert.That(_tutorial.IsOffered.CurrentValue, Is.False);
        }

        [Test]
        public void FinishedMatch_EndsTheTutorialAndItsOffer()
        {
            Welcome(isNewcomer: true);
            Found(isTutorial: true);
            Assert.That(_tutorial.IsRunning.CurrentValue, Is.True);
            Assert.That(_tutorial.IsOffered.CurrentValue, Is.True);

            _client.Receive(MessageType.MatchEnded, new MatchEnded(Match, 0, 10));

            Assert.That(_tutorial.IsRunning.CurrentValue, Is.False);
            Assert.That(_tutorial.IsOffered.CurrentValue, Is.False);
        }

        [Test]
        public void Running_FollowsTheMatchThePlayerIsIn()
        {
            Found(isTutorial: true);
            Found(isTutorial: false);
            Assert.That(_tutorial.IsRunning.CurrentValue, Is.False);

            Welcome(isNewcomer: true, Match, isTutorial: true);
            Assert.That(_tutorial.IsRunning.CurrentValue, Is.True);

            Welcome(isNewcomer: true);
            Assert.That(_tutorial.IsRunning.CurrentValue, Is.False);
        }

        private void Welcome(bool isNewcomer, Guid? match = null, bool isTutorial = false) =>
            _client.Receive(MessageType.Welcome, new Welcome(Guid.Empty, match, isNewcomer, isTutorial));

        private void Found(bool isTutorial) =>
            _client.Receive(MessageType.MatchFound, new MatchFound(Match, Matches.Seats(againstBot: true), IsTutorial: isTutorial));
    }
}
