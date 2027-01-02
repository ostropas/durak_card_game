using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.ActionBar;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Result;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.FakeTexts;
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
        private FakeRealtimeClient _client;
        private TutorialModel _tutorial;
        private TutorialGuide _guide;
        private FakeTexts _texts;
        private MatchText _matchText;
        private FakeProfileModel _profile;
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
            _client = new FakeRealtimeClient();
            _tutorial = new TutorialModel(_client, _lifetime);
            _tutorial.Initialize();
            _guide = new TutorialGuide(_tutorial, _playback, _match, _time, _lifetime);
            _guide.Initialize();
            _texts = new FakeTexts();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1200));
            _matchText = new MatchText(_texts);
            InitializeActionBar();
            new ResultPresenter(_result, _match, _playback, _match, _matchText, _texts, _navigation, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _guide.Dispose();
            _tutorial.Dispose();
            _play.Dispose();
            _playback.Dispose();
        }

        [Test]
        public void ActionButton_PlaysTheActionTheServerOffers()
        {
            _match.Value.Value = State(actions: new[] { Defend(TenOfClubs, SixOfClubs), Take() }, table: Table(SixOfClubs), defending: true);
            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Take)));
            Wait(1);
            _bar.Clicks.OnNext(Unit.Default);

            _match.Value.Value = State(actions: new[] { Attack(TenOfClubs), Done() }, table: Table(SixOfClubs));
            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Done)));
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

            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Take)));
        }

        [Test]
        public void Status_AsksForAMoveOnlyOnceItIsOffered()
        {
            _match.Value.Value = State(table: Table(SixOfClubs));
            Wait(1);
            _match.Value.Value = State(table: Table(SixOfClubs, EightOfHearts), actions: new[] { Done() }, events: Attacked(1, EightOfHearts));
            _match.Value.Value = State(table: Table(SixOfClubs, EightOfHearts, NineOfSpades), actions: new[] { Done() }, events: Attacked(1, NineOfSpades));
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.OpponentDefends)));

            _time.Advance(MatchFrames.Flight);

            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.ThrowInOrFinish)));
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
            Assert.That(_bar.TakeBack, Is.EqualTo(Text(TextId.TakeBackForPrice, "1\u00A0200")));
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
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.OpponentDefends)));

            _match.Refusals.OnNext(Unit.Default);

            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.NotEnoughCoins)));
            Assert.That(_bar.TakeBack, Is.EqualTo(Text(TextId.TakeBackForPrice, 25)));

            _match.Value.Value = State(table: Table(SixOfClubs), phase: MatchPhase.Taking);
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.OpponentTakesCards)));
        }

        [Test]
        public void Cancel_StopsTheSearchAndOpensTheMainMenu()
        {
            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Cancel)));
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
        public void TutorialWithoutADealYet_CannotBeCancelled()
        {
            ReceiveMatchFound(isTutorial: true);

            InitializeActionBar();

            Assert.That(_bar.Action, Is.Null);
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.LookingForOpponent)));
        }

        [Test]
        public void Status_IsEmptyWhileTheTutorialSaysWhatToDo()
        {
            ReceiveMatchFound(isTutorial: true);
            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { Done() });
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.ThrowInOrFinish)), "An attack that is not beaten yet needs no answer");

            _match.Value.Value = State(version: 8, table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, actions: new[] { Done() });

            Assert.That(_guide.HintOrNull.CurrentValue, Is.Not.Null);
            Assert.That(_bar.Status, Is.EqualTo(""));
            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Done)));
        }

        [Test]
        public void SearchForTheNextMatch_HasItsOwnPanel_SoTheActionBarStaysEmpty()
        {
            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Cancel)));

            _match.Search.Value = new NextMatchSearchState(NextMatchStage.Looking);

            Assert.That(_bar.Action, Is.Null);
            Assert.That(_bar.Status, Is.EqualTo(""));

            _match.Search.Value = new NextMatchSearchState(NextMatchStage.NotSearching);

            Assert.That(_bar.Action, Is.EqualTo(Text(TextId.Cancel)));
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.LookingForOpponent)));
        }

        [Test]
        public void Status_TellsTheDefenderWhatToDo()
        {
            var answers = new[] { Take() };

            AssertStatus(Text(TextId.BotAttacks), State(defending: true, againstBot: true));
            AssertStatus(Text(TextId.BeatOrTake, 1), State(table: Table(SixOfClubs), actions: answers, defending: true));
            AssertStatus(Text(TextId.BeatOrTake, 2), State(table: Table(SixOfClubs, EightOfHearts), actions: answers, defending: true));
            AssertStatus(
                Text(TextId.BeatOrTake, 1),
                State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs), new TableSlot(EightOfHearts, null) }, actions: answers, defending: true));
            AssertStatus(Text(TextId.YouTakeCards), State(table: Table(SixOfClubs), defending: true, phase: MatchPhase.Taking));
        }

        [Test]
        public void Status_SaysThatTheOpponentTransferredTheAttack()
        {
            var table = Table(EightOfHearts, EightOfDiamonds);
            var transfer = Transferred(0, EightOfDiamonds);

            AssertStatus(Text(TextId.TransferredBeatOrTake), State(table: table, actions: new[] { Take() }, defending: true, events: transfer));
            Wait(1);
            AssertStatus(
                Text(TextId.TransferredBeatOrTransfer),
                State(table: table, actions: new[] { Transfer(EightOfClubs), Take() }, defending: true, events: transfer));
            Wait(1);
            AssertStatus(Text(TextId.OpponentDefends), State(table: table, events: Transferred(1, EightOfDiamonds)));
        }

        [Test]
        public void Status_TellsWhatASelectedCardCanDo()
        {
            AssertStatus(Text(TextId.BeatTransferOrTake), State(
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
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.BeatTransferOrTake)));
            _play.Tap(EightOfClubs);
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.SwipeUpToTransfer)));
            _play.Tap(EightOfDiamonds);
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.BeatOnCardTransferBeside)));
        }

        [Test]
        public void Status_TellsTheAttackerWhatToDo()
        {
            var answers = new[] { Done() };

            AssertStatus(Text(TextId.YourAttack), State(actions: new[] { Attack(SixOfClubs) }));
            AssertStatus(Text(TextId.OpponentDefends), State(table: Table(SixOfClubs)));
            AssertStatus(Text(TextId.ThrowInOrFinish), State(table: Table(SixOfClubs), actions: answers));
            AssertStatus(Text(TextId.ThrowInOrWait), State(table: Table(SixOfClubs), actions: new[] { Attack(EightOfClubs) }));
            AssertStatus(Text(TextId.ThrowInMore), State(table: Table(SixOfClubs), actions: answers, phase: MatchPhase.Taking));
            AssertStatus(Text(TextId.BotTakesCards), State(table: Table(SixOfClubs), phase: MatchPhase.Taking, againstBot: true));
        }

        [Test]
        public void Status_DoesNotAskForAMoveWhenACardCanOnlyBeTakenBack()
        {
            var actions = new[] { TakeBack(25) };

            AssertStatus(Text(TextId.OpponentDefends), State(table: Table(SixOfClubs), actions: actions));
            AssertStatus(Text(TextId.OpponentAttacks), State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, actions: actions, defending: true));
        }

        [Test]
        public void Status_WithoutARunningMatch()
        {
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.LookingForOpponent)));
            _match.Found.Value = true;
            Assert.That(_bar.Status, Is.EqualTo(Text(TextId.WaitingForOpponent)));
            AssertStatus("", State(phase: MatchPhase.Finished));
        }

        [Test]
        public void Opponent_IsWhoeverPlaysTheSeatNow()
        {
            var againstBob = State(againstBot: false);

            Assert.That(_matchText.Opponent(againstBob, SeatStatus.Connected), Is.EqualTo(("Bob", (AvatarId?)AvatarId.Captain)));
            Assert.That(_matchText.Opponent(againstBob, SeatStatus.Disconnected), Is.EqualTo((Text(TextId.Offline), (AvatarId?)AvatarId.Captain)));
            Assert.That(_matchText.Opponent(againstBob, SeatStatus.PlayedByBot), Is.EqualTo((Text(TextId.Bot), (AvatarId?)null)));
            Assert.That(_matchText.Opponent(State(againstBot: true), SeatStatus.Connected), Is.EqualTo((Text(TextId.Bot), (AvatarId?)null)));
        }

        [Test]
        public void Bar_ShowsThePlayersAvatar()
        {
            Assert.That(_bar.Avatar, Is.EqualTo(AvatarId.Dancer));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Countess, 1200);

            Assert.That(_bar.Avatar, Is.EqualTo(AvatarId.Countess));
        }

        [TestCase(0, true, TextId.YouWin, TextId.BotIsDurak)]
        [TestCase(0, false, TextId.YouWin, TextId.OpponentIsDurak)]
        [TestCase(1, false, TextId.YouLose, TextId.YouAreDurak)]
        [TestCase(null, false, TextId.Draw, TextId.NobodyIsDurak)]
        public void Result_NamesTheDurak(int? loser, bool againstBot, TextId title, TextId details)
        {
            _match.Value.Value = State();
            Assert.That(_result.Shown, Is.Null);

            _match.Value.Value = State(phase: MatchPhase.Finished, loser: loser, againstBot: againstBot);
            Assert.That(_result.Shown, Is.EqualTo($"{Text(title)}: {Text(details)}"));

            _match.Value.Value = null;
            Assert.That(_result.Shown, Is.Null);
        }

        [Test]
        public void Result_OfAMatchTheOpponentConceded_SaysTheyLeft()
        {
            _match.Value.Value = State();

            _match.Value.Value = State(phase: MatchPhase.Finished, loser: 0, events: new[] { Conceded(0) });
            _time.Advance(MatchFrames.Flight);

            Assert.That(_result.Shown, Is.EqualTo($"{Text(TextId.YouWin)}: {Text(TextId.OpponentLeft)}"));
        }

        private static readonly TestCaseData[] Rewards =
        {
            new(16, 50L, $"{Text(TextId.CoinsWon, 50, "50")}    {Text(TextId.RatingChange, "+16")}"),
            new(0, 1200L, Text(TextId.CoinsWon, 1200, "1\u00A0200")),
            new(-16, 0L, Text(TextId.RatingChange, "-16")),
            new(0, 0L, Text(TextId.RatingUnchanged))
        };

        [TestCaseSource(nameof(Rewards))]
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
        public void ActionBar_FollowsALanguageSwitch()
        {
            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { Done(), TakeBack(25) });

            _texts.SelectNext();

            Assert.That(_bar.Status, Is.EqualTo(In(NextLanguage, TextId.ThrowInOrFinish)));
            Assert.That(_bar.Action, Is.EqualTo(In(NextLanguage, TextId.Done)));
            Assert.That(_bar.TakeBack, Is.EqualTo(In(NextLanguage, TextId.TakeBackForPrice, 25)));
        }

        [Test]
        public void Result_FollowsALanguageSwitch()
        {
            _match.Value.Value = State(phase: MatchPhase.Finished);
            _match.Ended.Value = new MatchEnded(Guid.NewGuid(), 0, 0);

            _texts.SelectNext();

            Assert.That(_result.Shown, Is.EqualTo($"{In(NextLanguage, TextId.Draw)}: {In(NextLanguage, TextId.NobodyIsDurak)}"));
            Assert.That(_result.Reward, Is.EqualTo(In(NextLanguage, TextId.RatingUnchanged)));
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

        private void InitializeActionBar() =>
            new ActionBarPresenter(_bar, _playback, _match, _match, _play, _profile, _tutorial, _guide, _matchText, _texts, _navigation, _time, _lifetime)
                .Initialize();

        private void ReceiveMatchFound(bool isTutorial) =>
            _client.Receive(MessageType.MatchFound, new MatchFound(Guid.NewGuid(), Seats(againstBot: true), IsTutorial: isTutorial));

        private void Wait(double seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));

        private void AssertStatus(string expected, MatchState state)
        {
            _match.Value.Value = state;
            Assert.That(_bar.Status, Is.EqualTo(expected));
        }
    }
}
