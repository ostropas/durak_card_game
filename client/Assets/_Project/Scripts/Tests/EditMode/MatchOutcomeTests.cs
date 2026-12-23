using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.ActionBar;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Result;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchOutcomeTests
    {
        private FakeMatch _match;
        private FakeActionBarView _bar;
        private FakeResultView _result;
        private FakeSceneNavigation _navigation;
        private FakeTimeProvider _time;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _bar = new FakeActionBarView();
            _result = new FakeResultView();
            _navigation = new FakeSceneNavigation();
            _time = new FakeTimeProvider();
            _lifetime = new ScopeLifetime();
            new ActionBarPresenter(_bar, _match, _match, _time, _lifetime).Initialize();
            new ResultPresenter(_result, _match, _match, _navigation, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [Test]
        public void ActionButton_PlaysTheActionTheServerOffers()
        {
            _match.Value.Value = State(actions: new[] { Defend(TenOfClubs, SixOfClubs), Take() }, table: Table(SixOfClubs), defending: true);
            Assert.That(_bar.Action, Is.EqualTo("Take"));
            Wait(1);
            _bar.Clicks.OnNext(Unit.Default);

            _match.Value.Value = State(actions: new[] { Attack(TenOfClubs), Done() }, table: Table(SixOfClubs));
            Assert.That(_bar.Action, Is.EqualTo("Done"));
            Wait(1);
            _bar.Clicks.OnNext(Unit.Default);

            _match.Value.Value = State(actions: new[] { Attack(TenOfClubs) });
            Assert.That(_bar.Action, Is.Null);
            Wait(1);
            _bar.Clicks.OnNext(Unit.Default);

            Assert.That(_match.Played, Is.EqualTo(new[] { Take(), Done() }));
        }

        [Test]
        public void DoubleTap_OnDone_DoesNotTakeTheCardsOfTheNextAttack()
        {
            _match.Value.Value = State(actions: new[] { Done() }, table: Table(SixOfClubs));
            Wait(1);
            _bar.Clicks.OnNext(Unit.Default);

            _match.Value.Value = State(actions: new[] { Take() }, table: Table(EightOfHearts), defending: true);
            Wait(0.39);
            _bar.Clicks.OnNext(Unit.Default);
            Assert.That(_match.Played, Is.EqualTo(new[] { Done() }));

            _match.Value.Value = State(actions: new[] { Take() }, table: Table(EightOfHearts, SixOfClubs), defending: true);
            Wait(0.01);
            _bar.Clicks.OnNext(Unit.Default);

            Assert.That(_match.Played, Is.EqualTo(new[] { Done(), Take() }));
        }

        [Test]
        public void Status_TellsTheDefenderWhatToDo()
        {
            var answers = new[] { Take() };

            AssertStatus("Bot is attacking", State(defending: true));
            AssertStatus("Beat the card or take", State(table: Table(SixOfClubs), actions: answers, defending: true));
            AssertStatus("Beat the cards or take", State(table: Table(SixOfClubs, EightOfHearts), actions: answers, defending: true));
            AssertStatus(
                "Beat the card or take",
                State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs), new TableSlot(EightOfHearts, null) }, actions: answers, defending: true));
            AssertStatus("You take the cards", State(table: Table(SixOfClubs), defending: true, phase: MatchPhase.Taking));
        }

        [Test]
        public void Status_TellsTheAttackerWhatToDo()
        {
            var answers = new[] { Done() };

            AssertStatus("Your attack: play any card", State(actions: new[] { Attack(SixOfClubs) }));
            AssertStatus("Bot is defending", State(table: Table(SixOfClubs)));
            AssertStatus("Throw in or finish", State(table: Table(SixOfClubs), actions: answers));
            AssertStatus("Throw in more?", State(table: Table(SixOfClubs), actions: answers, phase: MatchPhase.Taking));
            AssertStatus("Bot takes the cards", State(table: Table(SixOfClubs), phase: MatchPhase.Taking));
        }

        [Test]
        public void Status_WithoutARunningMatch()
        {
            Assert.That(_bar.Status, Is.EqualTo("Looking for a match..."));
            AssertStatus("", State(phase: MatchPhase.Finished));
        }

        [TestCase(0, "You win!: Bot is the durak")]
        [TestCase(1, "You lose: You are the durak")]
        [TestCase(null, "Draw: Nobody is the durak")]
        public void Result_NamesTheDurak(int? loser, string expected)
        {
            _match.Value.Value = State();
            Assert.That(_result.Shown, Is.Null);

            _match.Value.Value = State(phase: MatchPhase.Finished, loser: loser);
            Assert.That(_result.Shown, Is.EqualTo(expected));

            _match.Value.Value = null;
            Assert.That(_result.Shown, Is.Null);
        }

        [Test]
        public void ResultButtons_JoinAgainOrLeave()
        {
            _result.PlayAgain.OnNext(Unit.Default);
            Assert.That(_match.Joins, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.Empty);

            _result.MainMenu.OnNext(Unit.Default);

            Assert.That(_match.Joins, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
        }

        private void Wait(double seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));

        private void AssertStatus(string expected, MatchState state)
        {
            _match.Value.Value = state;
            Assert.That(_bar.Status, Is.EqualTo(expected));
        }
    }
}
