using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.FakeTexts;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TutorialGuideTests
    {
        private static readonly TableSlot[] Beaten = { new(SixOfClubs, TenOfClubs) };

        private FakeMatch _match;
        private FakeRealtimeClient _client;
        private FakeTimeProvider _time;
        private FakeTexts _texts;
        private FakeTutorialView _view;
        private TutorialModel _tutorial;
        private MatchPlayback _playback;
        private TutorialGuide _guide;
        private ScopeLifetime _lifetime;
        private int _version;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _client = new FakeRealtimeClient();
            _time = new FakeTimeProvider();
            _texts = new FakeTexts();
            _view = new FakeTutorialView();
            _lifetime = new ScopeLifetime();
            _tutorial = new TutorialModel(_client, _lifetime);
            _tutorial.Initialize();
            _playback = new MatchPlayback(_match, new FakeSettings(), _time, _lifetime);
            _playback.Initialize();
            _guide = new TutorialGuide(_tutorial, _playback, _match, _time, _lifetime);
            _guide.Initialize();
            new TutorialPresenter(_view, _guide, _texts, _lifetime).Initialize();
            _version = 1;
            Find(isTutorial: true);
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _guide.Dispose();
            _playback.Dispose();
            _tutorial.Dispose();
        }

        private static IEnumerable<TestCaseData> Turns()
        {
            yield return Turn("TheFirstAttack", () => State(actions: new[] { Attack(SixOfClubs) }, discard: 0),
                (TutorialStep.Goal, null), (TutorialStep.Trump, null), (TutorialStep.Attack, Attack(SixOfClubs)));
            yield return Turn("TheOpponentDefends", () => State(table: Table(SixOfClubs), actions: new[] { Attack(SixOfDiamonds) }));
            yield return Turn("TheAttackIsBeaten_ACardFits", () => State(table: Beaten, actions: new[] { Attack(SixOfDiamonds), Done() }),
                (TutorialStep.ThrowIn, Attack(SixOfDiamonds)));
            yield return Turn("TheAttackIsBeaten_NothingFits", () => State(table: Beaten, actions: new[] { Done() }),
                (TutorialStep.EndAttack, null));
            yield return Turn("ALaterAttack", () => State(actions: new[] { Attack(SixOfClubs) }, discard: 2),
                (TutorialStep.FreePlay, null));
            yield return Turn("DefenseInSuit", () => Defense(Table(SixOfClubs), Defend(SixOfDiamonds, SixOfClubs), Defend(TenOfClubs, SixOfClubs)),
                (TutorialStep.Draw, null), (TutorialStep.Beat, Defend(SixOfDiamonds, SixOfClubs)));
            yield return Turn("DefenseWithTrumpsOnly", () => Defense(Table(SixOfClubs), Defend(SixOfDiamonds, SixOfClubs)),
                (TutorialStep.Draw, null), (TutorialStep.BeatWithTrump, Defend(SixOfDiamonds, SixOfClubs)));
            yield return Turn("DefenseAgainstATrump", () => Defense(Table(SixOfDiamonds), Defend(TenOfDiamonds, SixOfDiamonds)),
                (TutorialStep.Draw, null), (TutorialStep.Beat, Defend(TenOfDiamonds, SixOfDiamonds)));
            yield return Turn("DefenseWithATransfer", () => Defense(Table(EightOfHearts), Transfer(EightOfClubs)),
                (TutorialStep.Draw, null), (TutorialStep.Transfer, Transfer(EightOfClubs)), (TutorialStep.Take, null));
            yield return Turn("TheOpponentTakes_ACardFits",
                () => State(table: Table(SixOfClubs), actions: new[] { Attack(SixOfDiamonds), Done() }, phase: MatchPhase.Taking),
                (TutorialStep.BotTakes, null));
            yield return Turn("TheOpponentTakes_NothingFits", () => State(table: Table(SixOfClubs), actions: new[] { Done() }, phase: MatchPhase.Taking));
            yield return Turn("TheDeckIsEmpty", () => State(table: Beaten, actions: new[] { Done() }, deck: 0),
                (TutorialStep.EmptyDeck, null), (TutorialStep.EndAttack, null));
        }

        [TestCaseSource(nameof(Turns))]
        public void EveryTurn_IsExplainedInOrder(Func<MatchState> turn, (TutorialStep, MatchAction)[] expected)
        {
            Assert.That(TutorialSteps.InOrderToExplain(turn()).Select(static hint => (hint.Step, hint.MoveOrNull)), Is.EqualTo(expected));
        }

        [Test]
        public void Explanations_FollowEachOtherAndEndWithTheMove()
        {
            Show(State(actions: new[] { Attack(SixOfClubs) }, discard: 0));
            Assert.That(_view.Hint, Is.EqualTo(new TutorialHint(TutorialStep.Goal)));

            TapNext();
            Assert.That(_view.Hint, Is.EqualTo(new TutorialHint(TutorialStep.Trump)));
            TapNext();
            Assert.That(_view.Hint, Is.EqualTo(new TutorialHint(TutorialStep.Attack, Attack(SixOfClubs))));
            TapNext();

            Assert.That(_view.Hint.Step, Is.EqualTo(TutorialStep.Attack), "Only the card itself moves the player on");
        }

        [Test]
        public void DoubleTapOnNext_SkipsNothing()
        {
            Show(State(actions: new[] { Attack(SixOfClubs) }, discard: 0));
            TapNext();

            _time.Advance(TimeSpan.FromSeconds(0.39));
            _view.Next.OnNext(Unit.Default);
            Assert.That(_view.Hint.Step, Is.EqualTo(TutorialStep.Trump));

            _time.Advance(TimeSpan.FromSeconds(0.01));
            _view.Next.OnNext(Unit.Default);
            Assert.That(_view.Hint.Step, Is.EqualTo(TutorialStep.Attack));
        }

        [Test]
        public void CardOnItsWay_HidesTheHint_AndARefusedOneBringsItBack()
        {
            Show(State(table: Beaten, actions: new[] { Attack(SixOfDiamonds) }));

            _match.BeingPlayed.Value = new[] { SixOfDiamonds };
            Assert.That(_view.Hint, Is.Null);

            _match.BeingPlayed.Value = Array.Empty<Card>();
            Assert.That(_view.Hint?.Step, Is.EqualTo(TutorialStep.ThrowIn));
        }

        [Test]
        public void StepThatWasPlayed_IsNotExplainedAgain()
        {
            Show(State(table: Beaten, actions: new[] { Attack(SixOfDiamonds), Done() }));
            Assert.That(_view.Hint?.Step, Is.EqualTo(TutorialStep.ThrowIn));

            Show(State(table: Table(SixOfClubs, SixOfDiamonds)));
            Show(State(table: Beaten, actions: new[] { Attack(TenOfDiamonds), Done() }));
            Assert.That(_view.Hint, Is.Null);

            Show(State(table: Beaten, actions: new[] { Done() }));
            Assert.That(_view.Hint?.Step, Is.EqualTo(TutorialStep.EndAttack));
        }

        [Test]
        public void OrdinaryMatch_HasNoHints()
        {
            Find(isTutorial: false);

            Show(State(actions: new[] { Attack(SixOfClubs) }, discard: 0));

            Assert.That(_view.Hint, Is.Null);
        }

        [Test]
        public void EveryStep_HasItsOwnWords()
        {
            var words = new Dictionary<TutorialStep, string>();
            foreach (var turn in Turns())
            {
                Show(((Func<MatchState>)turn.Arguments[0])());
                while (_view.Hint is { } hint)
                {
                    words[hint.Step] = _view.Text;
                    if (!hint.StopsTheGame)
                    {
                        break;
                    }

                    TapNext();
                }

                Show(State(defending: true));
            }

            // The other explanations of a defense come only after the transfer has been learned.
            Show(Defense(Table(EightOfHearts), Transfer(EightOfClubs)));
            words[_view.Hint.Step] = _view.Text;

            Assert.That(words.Keys, Is.EquivalentTo(Enum.GetValues(typeof(TutorialStep))));
            Assert.That(words.Values, Is.Unique);
        }

        [Test]
        public void Message_FollowsALanguageSwitch()
        {
            Show(State(table: Beaten, actions: new[] { Done() }));
            Assert.That(_view.Text, Is.EqualTo(
                $"{Text(TextId.TutorialEndAttack)}: {Text(TextId.TutorialEndAttackRule)} [{Text(TextId.TapDone)}]"));

            _texts.SelectNext();

            Assert.That(_view.Text, Is.EqualTo(
                $"{In(NextLanguage, TextId.TutorialEndAttack)}: {In(NextLanguage, TextId.TutorialEndAttackRule)} [{In(NextLanguage, TextId.TapDone)}]"));
        }

        private static TestCaseData Turn(string name, Func<MatchState> turn, params (TutorialStep, MatchAction)[] expected) =>
            new TestCaseData(turn, expected).SetName($"EveryTurn_IsExplainedInOrder({name})");

        private static MatchState Defense(TableSlot[] table, params MatchAction[] moves) =>
            State(table: table, actions: moves.Append(Take()).ToArray(), defending: true);

        private void Find(bool isTutorial) =>
            _client.Receive(MessageType.MatchFound, new MatchFound(Guid.NewGuid(), Seats(againstBot: true), IsTutorial: isTutorial));

        private void Show(MatchState state) =>
            _match.Value.Value = new MatchState(
                _version++,
                state.EventsSincePrevious,
                state.View,
                state.AvailableActions,
                state.Clock,
                state.Opponent);

        private void TapNext()
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            _view.Next.OnNext(Unit.Default);
        }
    }
}
