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
        private MatchPlayback _playback;
        private CardPlay _play;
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
            _playback = new MatchPlayback(_match, new FakeSettings(), _time, _lifetime);
            _playback.Initialize();
            _play = new CardPlay(_match, _playback, _match, _lifetime);
            _play.Initialize();
            new ActionBarPresenter(_bar, _playback, _match, _match, _play, _navigation, _time, _lifetime).Initialize();
            new ResultPresenter(_result, _match, _playback, _match, _navigation, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _play.Dispose();
            _playback.Dispose();
        }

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
        public void ActionButton_WaitsUntilTheCardItAnswersIsOnTheTable()
        {
            _match.Value.Value = State(table: Table(SixOfClubs), defending: true, phase: MatchPhase.Taking);
            Wait(1);
            _match.Value.Value = State(events: Taken(1, 1), defending: true);
            _match.Value.Value = State(table: Table(EightOfHearts), actions: new[] { Take() }, defending: true, events: Attacked(0, EightOfHearts));
            Assert.That(_bar.Action, Is.Null);

            _time.Advance(MatchFrames.Flight);
            Assert.That(_bar.Action, Is.Null);
            _time.Advance(MatchFrames.Flight);

            Assert.That(_bar.Action, Is.EqualTo("Take"));
        }

        [Test]
        public void Status_AsksForAMoveOnlyOnceItIsOffered()
        {
            _match.Value.Value = State(table: Table(SixOfClubs));
            Wait(1);
            _match.Value.Value = State(table: Table(SixOfClubs, EightOfHearts), actions: new[] { Done() }, events: Attacked(1, EightOfHearts));
            _match.Value.Value = State(table: Table(SixOfClubs, EightOfHearts, NineOfSpades), actions: new[] { Done() }, events: Attacked(1, NineOfSpades));
            Assert.That(_bar.Status, Is.EqualTo("Opponent is defending"));

            _time.Advance(MatchFrames.Flight);

            Assert.That(_bar.Status, Is.EqualTo("Throw in or finish"));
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

            _match.Value.Value = State(actions: new[] { Take() }, table: Table(EightOfHearts, SixOfClubs), defending: true, events: Attacked(0, SixOfClubs));
            Wait(0.01);
            _bar.Clicks.OnNext(Unit.Default);

            Assert.That(_match.Played, Is.EqualTo(new[] { Done(), Take() }));
        }

        [Test]
        public void TakeBackButton_ShowsThePriceOfTheServersOfferAndPlaysIt()
        {
            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { Attack(SixOfDiamonds), TakeBack(1200) });
            Assert.That(_bar.TakeBack, Is.EqualTo("Take back · 1 200"));
            Assert.That(_bar.Action, Is.Null);
            Wait(1);
            _bar.TakeBackClicks.OnNext(Unit.Default);
            Assert.That(_match.Played, Is.EqualTo(new[] { TakeBack(1200) }));

            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { Attack(SixOfDiamonds) });
            Assert.That(_bar.TakeBack, Is.Null);
            _bar.TakeBackClicks.OnNext(Unit.Default);
            Assert.That(_match.Played, Has.Count.EqualTo(1));
        }

        [Test]
        public void DoubleTap_OnTakeBack_DoesNotPayForTheCardBefore([Values(0.1, 0.6)] double secondsUntilTheUpdate)
        {
            _match.Value.Value = State(table: Table(SixOfClubs, SixOfDiamonds), actions: new[] { TakeBack(25) });
            Wait(1);
            _bar.TakeBackClicks.OnNext(Unit.Default);

            Wait(secondsUntilTheUpdate);
            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { TakeBack(25) }, events: TakenBack(1, SixOfDiamonds));
            Wait(0.39);
            _bar.TakeBackClicks.OnNext(Unit.Default);
            Assert.That(_match.Played, Is.EqualTo(new[] { TakeBack(25) }));

            Wait(0.01);
            _bar.TakeBackClicks.OnNext(Unit.Default);
            Assert.That(_match.Played, Is.EqualTo(new[] { TakeBack(25), TakeBack(25) }));
        }

        [Test]
        public void RefusedTakeBack_SaysWhyUntilTheMatchMovesOn()
        {
            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { TakeBack(25) });
            Assert.That(_bar.Status, Is.EqualTo("Opponent is defending"));

            _match.Refusals.OnNext(Unit.Default);

            Assert.That(_bar.Status, Is.EqualTo("Not enough coins"));
            Assert.That(_bar.TakeBack, Is.EqualTo("Take back · 25"));

            _match.Value.Value = State(table: Table(SixOfClubs), phase: MatchPhase.Taking);
            Assert.That(_bar.Status, Is.EqualTo("Opponent takes the cards"));
        }

        [Test]
        public void Cancel_StopsTheSearchAndOpensTheMainMenu()
        {
            Assert.That(_bar.Action, Is.EqualTo("Cancel"));
            _bar.Clicks.OnNext(Unit.Default);
            Assert.That(_navigation.Opened, Is.Empty, "The second tap on \"Play again\" must not cancel the search");
            Assert.That(_match.LeavesBeforeTheDeal, Is.Zero);
            Wait(1);

            _bar.Clicks.OnNext(Unit.Default);

            Assert.That(_match.LeavesBeforeTheDeal, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
            Assert.That(_match.Played, Is.Empty);
        }

        [Test]
        public void SearchForTheNextMatch_HasItsOwnPanel_SoTheActionBarStaysEmpty()
        {
            Assert.That(_bar.Action, Is.EqualTo("Cancel"));

            _match.Search.Value = NextMatchStage.Looking;

            Assert.That(_bar.Action, Is.Null);
            Assert.That(_bar.Status, Is.EqualTo(""));

            _match.Search.Value = NextMatchStage.NotSearching;

            Assert.That(_bar.Action, Is.EqualTo("Cancel"));
            Assert.That(_bar.Status, Is.EqualTo("Looking for an opponent..."));
        }

        [Test]
        public void Status_TellsTheDefenderWhatToDo()
        {
            var answers = new[] { Take() };

            AssertStatus("Bot is attacking", State(defending: true, againstBot: true));
            AssertStatus("Beat the card or take", State(table: Table(SixOfClubs), actions: answers, defending: true));
            AssertStatus("Beat the cards or take", State(table: Table(SixOfClubs, EightOfHearts), actions: answers, defending: true));
            AssertStatus(
                "Beat the card or take",
                State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs), new TableSlot(EightOfHearts, null) }, actions: answers, defending: true));
            AssertStatus("You take the cards", State(table: Table(SixOfClubs), defending: true, phase: MatchPhase.Taking));
        }

        [Test]
        public void Status_SaysThatTheOpponentTransferredTheAttack()
        {
            var table = Table(EightOfHearts, EightOfDiamonds);
            var transfer = Transferred(0, EightOfDiamonds);

            AssertStatus("Transferred!\nBeat or take", State(table: table, actions: new[] { Take() }, defending: true, events: transfer));
            Wait(1);
            AssertStatus(
                "Transferred!\nBeat or transfer",
                State(table: table, actions: new[] { Transfer(EightOfClubs), Take() }, defending: true, events: transfer));
            Wait(1);
            AssertStatus("Opponent is defending", State(table: table, events: Transferred(1, EightOfDiamonds)));
        }

        [Test]
        public void Status_TellsWhatASelectedCardCanDo()
        {
            AssertStatus("Beat, transfer or take", State(
                hand: new[] { TenOfDiamonds, EightOfClubs, EightOfDiamonds },
                table: Table(EightOfHearts),
                actions: new[]
                {
                    Defend(TenOfDiamonds, EightOfHearts),
                    Transfer(EightOfClubs),
                    Defend(EightOfDiamonds, EightOfHearts),
                    Transfer(EightOfDiamonds),
                    Take()
                },
                defending: true));

            _play.Tap(TenOfDiamonds);
            Assert.That(_bar.Status, Is.EqualTo("Beat, transfer or take"));
            _play.Tap(EightOfClubs);
            Assert.That(_bar.Status, Is.EqualTo("Swipe up to transfer"));
            _play.Tap(EightOfDiamonds);
            Assert.That(_bar.Status, Is.EqualTo("On a card: beat\nBeside: transfer"));
        }

        [Test]
        public void Status_TellsTheAttackerWhatToDo()
        {
            var answers = new[] { Done() };

            AssertStatus("Your attack: play any card", State(actions: new[] { Attack(SixOfClubs) }));
            AssertStatus("Opponent is defending", State(table: Table(SixOfClubs)));
            AssertStatus("Throw in or finish", State(table: Table(SixOfClubs), actions: answers));
            AssertStatus("Throw in or wait", State(table: Table(SixOfClubs), actions: new[] { Attack(EightOfClubs) }));
            AssertStatus("Throw in more?", State(table: Table(SixOfClubs), actions: answers, phase: MatchPhase.Taking));
            AssertStatus("Bot takes the cards", State(table: Table(SixOfClubs), phase: MatchPhase.Taking, againstBot: true));
        }

        [Test]
        public void Status_DoesNotAskForAMoveWhenACardCanOnlyBeTakenBack()
        {
            var actions = new[] { TakeBack(25) };

            AssertStatus("Opponent is defending", State(table: Table(SixOfClubs), actions: actions));
            AssertStatus("Opponent is attacking", State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, actions: actions, defending: true));
        }

        [Test]
        public void Status_WithoutARunningMatch()
        {
            Assert.That(_bar.Status, Is.EqualTo("Looking for an opponent..."));
            _match.Found.Value = true;
            Assert.That(_bar.Status, Is.EqualTo("Waiting for the opponent..."));
            AssertStatus("", State(phase: MatchPhase.Finished));
        }

        [TestCase(false, SeatStatus.Connected, "Opponent")]
        [TestCase(false, SeatStatus.Disconnected, "Offline")]
        [TestCase(false, SeatStatus.PlayedByBot, "Bot")]
        [TestCase(true, SeatStatus.Connected, "Bot")]
        public void OpponentName_TellsWhoIsAtTheSeat(bool againstBot, SeatStatus status, string expected) =>
            Assert.That(MatchText.OpponentName(State(againstBot: againstBot), status), Is.EqualTo(expected));

        [TestCase(0, true, "You win!: Bot is the durak")]
        [TestCase(0, false, "You win!: Opponent is the durak")]
        [TestCase(1, false, "You lose: You are the durak")]
        [TestCase(null, false, "Draw: Nobody is the durak")]
        public void Result_NamesTheDurak(int? loser, bool againstBot, string expected)
        {
            _match.Value.Value = State();
            Assert.That(_result.Shown, Is.Null);

            _match.Value.Value = State(phase: MatchPhase.Finished, loser: loser, againstBot: againstBot);
            Assert.That(_result.Shown, Is.EqualTo(expected));

            _match.Value.Value = null;
            Assert.That(_result.Shown, Is.Null);
        }

        [Test]
        public void Result_OfAMatchTheOpponentConceded_SaysTheyLeft()
        {
            _match.Value.Value = State();

            _match.Value.Value = State(phase: MatchPhase.Finished, loser: 0, events: new[] { Conceded(0) });
            _time.Advance(MatchFrames.Flight);

            Assert.That(_result.Shown, Is.EqualTo("You win!: Opponent left the match"));
        }

        [TestCase(16, 50, "+50 coins    +16 rating")]
        [TestCase(0, 1200, "+1 200 coins")]
        [TestCase(-16, 0, "-16 rating")]
        [TestCase(0, 0, "Rating unchanged")]
        public void Reward_IsShownOnceTheServerHasStoredTheResult(int ratingDelta, long prize, string expected)
        {
            _match.Value.Value = State(phase: MatchPhase.Finished, loser: 0);
            Assert.That(_result.Reward, Is.Empty);

            _match.Ended.Value = new MatchEnded(Guid.NewGuid(), ratingDelta, prize);
            Assert.That(_result.Reward, Is.EqualTo(expected));

            _match.Ended.Value = null;
            Assert.That(_result.Reward, Is.Empty);
        }

        [Test]
        public void ResultButtons_PlayAgainOrLeave()
        {
            _result.PlayAgain.OnNext(Unit.Default);
            Assert.That(_match.SearchesForTheNextMatch, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.Empty);

            _result.MainMenu.OnNext(Unit.Default);

            Assert.That(_match.SearchesForTheNextMatch, Is.EqualTo(1));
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
